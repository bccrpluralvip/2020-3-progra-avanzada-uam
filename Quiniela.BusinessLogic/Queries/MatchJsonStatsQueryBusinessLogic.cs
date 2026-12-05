using Microsoft.EntityFrameworkCore;
using Npgsql;
using Quiniela.Model;

namespace Quiniela.BusinessLogic.Queries;

public sealed class MatchJsonStatsQueryBusinessLogic(QuinielaDbContext context)
{
    public async Task<(IReadOnlyList<MatchJsonStatRecord> Matches, bool HasNextPage)> SearchAsync(
        Sport sport,
        string jsonStat,
        decimal? minimum,
        decimal? maximum,
        DateOnly from,
        DateOnly through,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        var sportParameter = new NpgsqlParameter<Sport> { TypedValue = sport, DataTypeName = "user_25.sport" };
        var start = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = through.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        var offset = (pageNumber - 1L) * pageSize;

        // One candidate value must satisfy both bounds. EXISTS keeps one row per match.
        var matches = await context.Database.SqlQuery<MatchJsonStatRecord>($"""
            SELECT m.match_id AS "MatchId", m.played_at AS "PlayedAt",
                   home.name AS "HomeTeamName", away.name AS "AwayTeamName",
                   m.home_score AS "HomeScore", m.away_score AS "AwayScore",
                   CASE WHEN jsonb_typeof(stat.value) = 'number' THEN stat.value::text END AS "MatchStat",
                   stat.value ->> 'home' AS "HomeStat", stat.value ->> 'away' AS "AwayStat"
            FROM user_25.matches AS m
            JOIN user_25.teams AS home ON home.team_id = m.home_team_id
            JOIN user_25.teams AS away ON away.team_id = m.away_team_id
            CROSS JOIN LATERAL (SELECT m.stats_json -> {jsonStat} AS value) AS stat
            WHERE m.sport = {sportParameter}
              AND m.played_at >= {start} AND m.played_at <= {end}
              AND EXISTS (
                  SELECT 1
                  FROM (VALUES (stat.value), (stat.value -> 'home'), (stat.value -> 'away')) AS candidate(value)
                  CROSS JOIN LATERAL (
                      SELECT CASE WHEN jsonb_typeof(candidate.value) = 'number' THEN candidate.value::numeric END AS value
                  ) AS number
                  WHERE number.value >= COALESCE(CAST({minimum} AS numeric), number.value)
                    AND number.value <= COALESCE(CAST({maximum} AS numeric), number.value)
              )
            ORDER BY m.played_at DESC, m.match_id DESC
            LIMIT {pageSize + 1L} OFFSET {offset}
            """).ToListAsync(cancellationToken);

        var hasNextPage = matches.Count > pageSize;
        if (hasNextPage)
        {
            matches.RemoveAt(pageSize);
        }

        return (matches, hasNextPage);
    }
}

public sealed record MatchJsonStatRecord(
    int MatchId,
    DateTime PlayedAt,
    string HomeTeamName,
    string AwayTeamName,
    int? HomeScore,
    int? AwayScore,
    string? MatchStat,
    string? HomeStat,
    string? AwayStat);
