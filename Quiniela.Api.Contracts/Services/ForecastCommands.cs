using Microsoft.EntityFrameworkCore;
using Quiniela.Api.Contracts;
using Quiniela.Model;

namespace Quiniela.Api.Services;

public sealed class ForecastCommands(
    QuinielaDbContext db, IEntityApiService<ForecastRequest, ForecastResponse> forecasts)
{
    public Task<(int Id, ForecastResponse Response)> CreateAsync(
        ForecastRequest request, CancellationToken cancellationToken) =>
        forecasts.CreateAsync(ResolveSubmission(request), cancellationToken);

    public async Task<(int PreviousMatchId, ForecastResponse Response)?> UpdateAsync(
        int id, ForecastRequest request, CancellationToken cancellationToken)
    {
        var forecast = await db.Forecasts.SingleOrDefaultAsync(item => item.ForecastId == id, cancellationToken);
        if (forecast is null)
        {
            return null;
        }

        var previousMatchId = forecast.MatchId;
        ApiMappings.Apply(forecast, ResolveSubmission(request, forecast));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        var response = await forecasts.GetByIdAsync(id, cancellationToken);
        return response is null ? null : (previousMatchId, response);
    }

    public async Task<int?> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var forecast = await db.Forecasts.SingleOrDefaultAsync(item => item.ForecastId == id, cancellationToken);
        if (forecast is null)
        {
            return null;
        }

        db.Forecasts.Remove(forecast);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return forecast.MatchId;
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }
    }

    private ForecastRequest ResolveSubmission(ForecastRequest request, Forecast? existing = null)
    {
        if (db.CanReadAllForecasts)
        {
            if (request.UserId is not > 0 || request.SubmittedAt is null)
            {
                throw new ArgumentException("A forecast requires a valid owner and submission time.");
            }

            return request;
        }

        return request with
        {
            UserId = db.OwnForecastUserId ?? throw new InvalidOperationException("A forecast owner is required."),
            SubmittedAt = existing is not null && existing.MatchId == request.MatchId
                ? new DateTimeOffset(existing.SubmittedAt)
                : DateTimeOffset.UtcNow
        };
    }
}
