using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Quiniela.Model;

namespace Quiniela.Authentication;

public sealed class LocalProfiles(QuinielaDbContext db)
{
    private NpgsqlConnection Connection => (NpgsqlConnection)db.Database.GetDbConnection();

    public async Task<long> SignInAsync(
        string provider, string subject, string? name, string? email, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await using var insert = Connection.CreateCommand();
        insert.CommandText = """
                INSERT INTO user_25.auth_profiles (provider, subject, display_name, email)
                VALUES ($1, $2, $3, $4)
                ON CONFLICT (provider, subject) DO NOTHING
                RETURNING profile_id
                """;
        SetProfileParameters(insert, provider, subject, name, email);

        long profileId;
        if (await insert.ExecuteScalarAsync(cancellationToken) is long newProfileId)
        {
            profileId = newProfileId;
            await using var grant = Connection.CreateCommand();
            grant.CommandText = "INSERT INTO user_25.auth_profile_roles (profile_id, role_name) VALUES ($1, 'Quinieler')";
            grant.Parameters.Add(new NpgsqlParameter<long> { TypedValue = profileId });
            await grant.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            await using var update = Connection.CreateCommand();
            update.CommandText = """
                UPDATE user_25.auth_profiles SET display_name = $3, email = $4
                WHERE provider = $1 AND subject = $2
                RETURNING profile_id
                """;
            SetProfileParameters(update, provider, subject, name, email);
            profileId = (long)(await update.ExecuteScalarAsync(cancellationToken))!;
        }

        // Locking the profile via INSERT or UPDATE serializes sign-ins for the same identity.
        await using var link = Connection.CreateCommand();
        link.CommandText = """
            WITH new_user AS (
                INSERT INTO user_25.users (username, email)
                SELECT $2, $3
                FROM user_25.auth_profiles AS profile
                JOIN user_25.auth_profile_roles AS grant_row USING (profile_id)
                WHERE profile.profile_id = $1 AND profile.forecast_user_id IS NULL
                  AND grant_row.role_name = 'Quinieler'
                RETURNING user_id
            )
            UPDATE user_25.auth_profiles SET forecast_user_id = new_user.user_id
            FROM new_user WHERE profile_id = $1
            """;
        var username = $"quinieler-{Guid.NewGuid():N}";
        link.Parameters.Add(new NpgsqlParameter<long> { TypedValue = profileId });
        link.Parameters.Add(new NpgsqlParameter<string> { TypedValue = username });
        link.Parameters.Add(new NpgsqlParameter<string> { TypedValue = $"{username}@quiniela.invalid" });
        await link.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return profileId;
    }

    private static void SetProfileParameters(NpgsqlCommand command, string provider, string subject, string? name, string? email)
    {
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = provider });
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = subject });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)name ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)email ?? DBNull.Value });
    }

    internal async Task<(IReadOnlyList<string> Roles, int? ForecastUserId)> GetAccessAsync(
        long profileId, CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = Connection.CreateCommand();
            command.CommandText = """
                SELECT COALESCE(grant_row.role_name, 'Visitor'), profile.forecast_user_id
                FROM user_25.auth_profiles AS profile
                LEFT JOIN user_25.auth_profile_roles AS grant_row USING (profile_id)
                WHERE profile.profile_id = $1
                """;
            command.Parameters.Add(new NpgsqlParameter<long> { TypedValue = profileId });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var roles = new List<string>();
            int? forecastUserId = null;
            while (await reader.ReadAsync(cancellationToken))
            {
                roles.Add(reader.GetString(0));
                forecastUserId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
            }

            return (roles, forecastUserId);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
