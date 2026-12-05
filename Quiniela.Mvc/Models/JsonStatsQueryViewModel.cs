using Microsoft.AspNetCore.Mvc.Rendering;
using Quiniela.BusinessLogic.Queries;
using Quiniela.Model;

namespace Quiniela.Mvc.Models;

public sealed class JsonStatsQueryViewModel
{
    public Sport? Sport { get; set; }
    public string? JsonStat { get; set; }
    public JsonStatComparison Comparison { get; set; }
    public decimal? Value { get; set; }
    public decimal? UpperValue { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? Through { get; set; }
    public int PageSize { get; set; } = JsonStatsQueryOptions.DefaultPageSize;
    public int PageNumber { get; set; } = 1;
    public bool Search { get; set; }

    public IReadOnlyList<SelectListItem> Sports { get; set; } = [];
    public IReadOnlyList<SelectListItem> Stats { get; set; } = [];
    public IReadOnlyList<MatchJsonStatRecord> Matches { get; set; } = [];
    public bool HasResults { get; set; }
    public bool HasNextPage { get; set; }
    public int MaxDateRangeDays { get; set; }
    public int MaxPageSize { get; set; }
}

public enum JsonStatComparison
{
    Equal,
    LessThanOrEqual,
    GreaterThanOrEqual,
    Between
}

public sealed class JsonStatsQueryOptions
{
    public const int DefaultPageSize = 10;

    public int MaxDateRangeDays { get; set; }
    public int MaxPageSize { get; set; }
}
