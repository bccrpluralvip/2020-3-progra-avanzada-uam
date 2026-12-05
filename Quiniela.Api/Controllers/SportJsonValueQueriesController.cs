using Microsoft.AspNetCore.Mvc;
using Quiniela.Api.Contracts;
using Quiniela.BusinessLogic.Queries;
using Quiniela.Model;

namespace Quiniela.Api.Controllers;

[ApiController]
[Route("api/queries/sports-json-values")]
public sealed class SportJsonValueQueriesController(SportJsonValueQueryBusinessLogic queries) : ControllerBase
{
    [HttpGet("by-sport/{sportName}")]
    [ProducesResponseType(typeof(IReadOnlyList<SportJsonValueResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<SportJsonValueResponse>>> GetBySport(
        string sportName,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<Sport>(sportName, ignoreCase: true, out var sport) ||
            !string.Equals(sportName, Enum.GetName(sport), StringComparison.OrdinalIgnoreCase))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid sport name", detail: $"Use one of: {string.Join(", ", Enum.GetNames<Sport>())}.");
        }

        var stats = await queries.GetBySportAsync(sport, pageNumber, pageSize, cancellationToken);
        return Ok(stats.Select(stat => new SportJsonValueResponse(stat.JsonStat, stat.DisplayJsonStat)).ToArray());
    }
}
