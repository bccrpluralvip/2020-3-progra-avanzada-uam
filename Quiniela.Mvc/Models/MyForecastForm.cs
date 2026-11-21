using System.ComponentModel.DataAnnotations;

namespace Quiniela.Mvc.Models;

public sealed class MyForecastForm
{
    [Required, Range(0, int.MaxValue)]
    [Display(Name = "Predicted home score")]
    public int? HomeScore { get; set; }

    [Required, Range(0, int.MaxValue)]
    [Display(Name = "Predicted away score")]
    public int? AwayScore { get; set; }
}
