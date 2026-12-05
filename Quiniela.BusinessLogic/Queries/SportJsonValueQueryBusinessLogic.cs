using Microsoft.EntityFrameworkCore;
using Quiniela.Model;

namespace Quiniela.BusinessLogic.Queries;

public sealed class SportJsonValueQueryBusinessLogic(QuinielaDbContext context)
{
    /// <summary>Returns a one-based page of a sport's JSON stats ordered by stat key.</summary>
    public Task<List<SportJsonValueRecord>> GetBySportAsync(
        Sport sport,
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        var offset = (pageNumber - 1L) * pageSize;
        if (offset > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(pageNumber), "The requested page offset is too large.");
        }

        return QueryBySport(sport).Skip((int)offset).Take(pageSize).ToListAsync(cancellationToken);
    }

    public Task<List<SportJsonValueRecord>> GetAllBySportAsync(Sport sport, CancellationToken cancellationToken) =>
        QueryBySport(sport).ToListAsync(cancellationToken);

    private IQueryable<SportJsonValueRecord> QueryBySport(Sport sport) =>
        context.SportJsonValues
            .AsNoTracking()
            .Where(value => value.Sport == sport)
            .OrderBy(value => value.JsonStat)
            .Select(value => new SportJsonValueRecord(value.JsonStat, value.DisplayJsonStat));
}

public sealed record SportJsonValueRecord(string JsonStat, string DisplayJsonStat);
