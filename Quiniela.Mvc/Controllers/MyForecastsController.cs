using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Quiniela.Authentication;
using Quiniela.Model;
using Quiniela.Mvc.Models;

namespace Quiniela.Mvc.Controllers;

[Authorize(Policy = QuinielaAuthorization.OwnForecastsPolicy)]
public sealed class MyForecastsController(QuinielaDbContext db) : Controller
{
    private int OwnerId => QuinielaAuthorization.OwnForecastUserId(User)!.Value;
    private IQueryable<Forecast> OwnForecasts => db.Forecasts.Where(forecast => forecast.UserId == OwnerId);

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await OwnForecasts.AsNoTracking()
        .Include(forecast => forecast.Match).ThenInclude(match => match.HomeTeam)
        .Include(forecast => forecast.Match).ThenInclude(match => match.AwayTeam)
        .OrderByDescending(forecast => forecast.SubmittedAt).ThenByDescending(forecast => forecast.ForecastId)
        .ToListAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var forecast = await OwnForecasts.AsNoTracking().SingleOrDefaultAsync(item => item.MatchId == id, cancellationToken);
        return await ShowFormAsync(id, new MyForecastForm
        {
            HomeScore = forecast?.PredictedHomeScore,
            AwayScore = forecast?.PredictedAwayScore
        }, forecast is not null, cancellationToken);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MyForecastForm model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var exists = await OwnForecasts.AnyAsync(item => item.MatchId == id, cancellationToken);
            return await ShowFormAsync(id, model, exists, cancellationToken);
        }

        var forecast = await OwnForecasts.SingleOrDefaultAsync(item => item.MatchId == id, cancellationToken);
        var isExisting = forecast is not null;
        if (forecast is null)
        {
            var submittedAt = DateTime.UtcNow;
            if (!await db.Matches.AnyAsync(match => match.MatchId == id && match.PlayedAt >= submittedAt, cancellationToken))
            {
                return await ShowFormAsync(id, model, false, cancellationToken);
            }

            forecast = new Forecast { MatchId = id, UserId = OwnerId, SubmittedAt = submittedAt };
            db.Forecasts.Add(forecast);
        }

        forecast.PredictedHomeScore = model.HomeScore!.Value;
        forecast.PredictedAwayScore = model.AwayScore!.Value;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error is DbUpdateConcurrencyException ||
            error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RaiseException })
        {
            ModelState.AddModelError(string.Empty, "The forecast or match changed. Reload the page and try again.");
            return await ShowFormAsync(id, model, isExisting, cancellationToken);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var forecast = await OwnForecasts.SingleOrDefaultAsync(item => item.ForecastId == id, cancellationToken);
        if (forecast is null)
        {
            return NotFound();
        }

        db.Forecasts.Remove(forecast);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ShowFormAsync(int matchId, MyForecastForm model, bool isExisting,
        CancellationToken cancellationToken)
    {
        var match = await db.Matches.Where(match => match.MatchId == matchId)
            .Select(match => new { Name = match.HomeTeam.Name + " vs " + match.AwayTeam.Name, match.PlayedAt })
            .SingleOrDefaultAsync(cancellationToken);
        if (match is null)
        {
            return NotFound();
        }

        ViewData["MatchName"] = match.Name;
        ViewData["MatchId"] = matchId;
        ViewData["CanSave"] = isExisting || match.PlayedAt >= DateTime.UtcNow;
        return View("Edit", model);
    }
}
