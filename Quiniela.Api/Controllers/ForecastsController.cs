using Microsoft.AspNetCore.Authorization;
using Quiniela.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Quiniela.Api.Contracts;
using Quiniela.Api.Hubs;
using Quiniela.Api.Services;

namespace Quiniela.Api.Controllers;

[ApiController]
[Route("api/forecasts")]
public sealed class ForecastsController(
    IEntityApiService<ForecastRequest, ForecastResponse> service,
    ForecastCommands commands,
    IHubContext<ForecastsChartHub> hubContext) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ForecastResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ForecastResponse>>> GetAll(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        Ok(await service.GetAllAsync(pageNumber, pageSize, cancellationToken));

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ForecastResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ForecastResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var response = await service.GetByIdAsync(id, cancellationToken);
        return response is null ? NotFound() : Ok(response);
    }

    [Authorize(Policy = QuinielaAuthorization.ForecastWritePolicy)]
    [HttpPost]
    [ProducesResponseType(typeof(ForecastResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ForecastResponse>> Create(
        [FromBody] ForecastRequest request,
        CancellationToken cancellationToken)
    {
        var (id, response) = await commands.CreateAsync(request, cancellationToken);
        await NotifyMatchChangedAsync(response.Match.MatchId, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, response);
    }

    [Authorize(Policy = QuinielaAuthorization.ForecastWritePolicy)]
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ForecastResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ForecastResponse>> Update(
        int id,
        [FromBody] ForecastRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.UpdateAsync(id, request, cancellationToken);
        if (result is not { } updated)
        {
            return NotFound();
        }

        if (updated.PreviousMatchId != updated.Response.Match.MatchId)
        {
            await NotifyMatchChangedAsync(updated.PreviousMatchId, cancellationToken);
        }

        await NotifyMatchChangedAsync(updated.Response.Match.MatchId, cancellationToken);
        return Ok(updated.Response);
    }

    [Authorize(Policy = QuinielaAuthorization.ForecastWritePolicy)]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var matchId = await commands.DeleteAsync(id, cancellationToken);
        if (matchId is null)
        {
            return NotFound();
        }

        await NotifyMatchChangedAsync(matchId.Value, cancellationToken);
        return NoContent();
    }

    private Task NotifyMatchChangedAsync(int matchId, CancellationToken cancellationToken) =>
        hubContext.Clients
            .Group(ForecastsChartHub.GetMatchGroupName(matchId))
            .SendAsync("ForecastsChanged", matchId, cancellationToken);
}
