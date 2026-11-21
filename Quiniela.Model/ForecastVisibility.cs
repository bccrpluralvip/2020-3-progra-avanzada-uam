using Microsoft.EntityFrameworkCore;

namespace Quiniela.Model;

public partial class QuinielaDbContext
{
    public bool CanReadAllForecasts { get; private set; } = true;
    public int? OwnForecastUserId { get; private set; }

    public void SetForecastVisibility(bool canReadAll, int? ownUserId)
    {
        CanReadAllForecasts = canReadAll;
        OwnForecastUserId = ownUserId;
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Forecast>().HasQueryFilter(forecast =>
            CanReadAllForecasts || (OwnForecastUserId != null && forecast.UserId == OwnForecastUserId));
        modelBuilder.Entity<Forecast>().Property(forecast => forecast.UserId).IsConcurrencyToken();
    }
}
