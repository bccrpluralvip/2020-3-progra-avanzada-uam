using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Options;
using Quiniela.Api.Contracts;
using Quiniela.BusinessLogic.Queries;
using Quiniela.Model;
using Quiniela.Mvc.Models;
using Quiniela.Mvc.Services;

namespace Quiniela.Mvc.Controllers;

[Route("JsonStatsQuery")]
public sealed class JsonStatsQueryController(
    MatchesApiClient api,
    SportJsonValueQueryBusinessLogic catalog,
    MatchJsonStatsQueryBusinessLogic queries,
    IOptions<JsonStatsQueryOptions> options,
    ILogger<JsonStatsQueryController> logger) : Controller
{
    private static readonly TimeSpan CatalogApiTimeout = TimeSpan.FromSeconds(4);

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [Bind("Sport,JsonStat,Comparison,Value,UpperValue,From,Through,PageSize,PageNumber,Search")]
        JsonStatsQueryViewModel model,
        CancellationToken cancellationToken)
    {
        model.MaxDateRangeDays = options.Value.MaxDateRangeDays;
        model.MaxPageSize = options.Value.MaxPageSize;
        model.Sports = Enum.GetValues<Sport>()
            .Select(sport => new SelectListItem(sport.ToString(), sport.ToString()))
            .ToArray();

        if (model.Sport is { } sport && Enum.IsDefined(sport))
        {
            var stats = await LoadStatsAsync(sport, cancellationToken);
            model.Stats = stats.Select(stat => new SelectListItem(stat.DisplayJsonStat, stat.JsonStat)).ToArray();
        }

        if (!model.Search)
        {
            return View(model);
        }

        ValidateSearch(model);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (minimum, maximum) = model.Comparison switch
        {
            JsonStatComparison.LessThanOrEqual => (null, model.Value),
            JsonStatComparison.GreaterThanOrEqual => (model.Value, null),
            JsonStatComparison.Between => (model.Value, model.UpperValue),
            _ => (model.Value, model.Value)
        };

        (model.Matches, model.HasNextPage) = await queries.SearchAsync(
            model.Sport!.Value, model.JsonStat!, minimum, maximum, model.From!.Value, model.Through!.Value,
            model.PageNumber, model.PageSize, cancellationToken);
        model.HasResults = true;
        return View(model);
    }

    [HttpGet("stats")]
    public async Task<ActionResult<IReadOnlyList<SportJsonValueResponse>>> GetStats(
        Sport? sport,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || sport is null || !Enum.IsDefined(sport.Value))
        {
            return BadRequest();
        }

        return Ok(await LoadStatsAsync(sport.Value, cancellationToken));
    }

    private async Task<IReadOnlyList<SportJsonValueResponse>> LoadStatsAsync(Sport sport, CancellationToken cancellationToken)
    {
        using var apiTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        apiTimeout.CancelAfter(CatalogApiTimeout);
        try
        {
            var stats = await api.TryGetSportJsonValuesAsync(sport, apiTimeout.Token);
            if (stats is not null)
            {
                return stats;
            }

            logger.LogWarning("The stat catalog API route returned 404 for {Sport}. Reading the catalog from PostgreSQL.", sport);
        }
        catch (ApiConnectionException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The stat catalog API is unavailable for {Sport}. Reading the catalog from PostgreSQL.", sport);
        }

        var catalogStats = await catalog.GetAllBySportAsync(sport, cancellationToken);
        return catalogStats.Select(stat => new SportJsonValueResponse(stat.JsonStat, stat.DisplayJsonStat)).ToArray();
    }

    private void ValidateSearch(JsonStatsQueryViewModel model)
    {
        if (model.Sport is null || !Enum.IsDefined(model.Sport.Value))
        {
            ModelState.AddModelError(nameof(model.Sport), "Select a sport.");
        }
        else if (!model.Stats.Any(stat => stat.Value == model.JsonStat))
        {
            ModelState.AddModelError(nameof(model.JsonStat), "Select a statistic for this sport.");
        }

        if (model.Value is null)
        {
            ModelState.AddModelError(nameof(model.Value), "Enter a numeric value.");
        }

        if (model.Comparison == JsonStatComparison.Between)
        {
            if (model.UpperValue is null)
            {
                ModelState.AddModelError(nameof(model.UpperValue), "Enter an upper value.");
            }
            else if (model.UpperValue < model.Value)
            {
                ModelState.AddModelError(nameof(model.UpperValue), "The upper value must be at least the lower value.");
            }
        }

        if (model.From is null)
        {
            ModelState.AddModelError(nameof(model.From), "Enter a start date.");
        }

        if (model.Through is not { } through)
        {
            ModelState.AddModelError(nameof(model.Through), "Enter an end date.");
        }
        else if (model.From is { } from)
        {
            var days = through.DayNumber - from.DayNumber + 1;
            if (days < 1)
            {
                ModelState.AddModelError(nameof(model.Through), "The end date must be on or after the start date.");
            }
            else if (days > model.MaxDateRangeDays)
            {
                ModelState.AddModelError(nameof(model.Through), $"Choose a range of at most {model.MaxDateRangeDays} days.");
            }
        }

        if (model.PageSize < 1 || model.PageSize > model.MaxPageSize)
        {
            ModelState.AddModelError(nameof(model.PageSize), $"Enter a page size from 1 to {model.MaxPageSize}.");
        }

        if (model.PageNumber < 1)
        {
            ModelState.AddModelError(nameof(model.PageNumber), "The page number must be at least 1.");
        }
    }
}
