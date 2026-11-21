using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Quiniela.Model;

namespace Quiniela.Authentication;

public static class QuinielaAuthorization
{
    public const string WritePolicy = "WriteQuiniela";
    public const string AdminPolicy = "AdministerQuiniela";
    public const string ForecastWritePolicy = "WriteForecasts";
    public const string OwnForecastsPolicy = "ManageOwnForecasts";
    public const string Admin = "Admin";
    public const string Visitor = "Visitor";
    public const string Member = "User";
    public const string Quinieler = "Quinieler";
    private const string ForecastUserIdClaim = "quiniela:forecast-user-id";

    public static bool CanReadAllForecasts(ClaimsPrincipal principal) =>
        principal.IsInRole(Member) || principal.IsInRole(Admin);

    public static int? OwnForecastUserId(ClaimsPrincipal principal) =>
        principal.IsInRole(Quinieler) &&
        int.TryParse(principal.FindFirstValue(ForecastUserIdClaim), out var id) && id > 0 ? id : null;

    internal static Claim ForecastOwnerClaim(int id) => new(ForecastUserIdClaim,
        id.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static IApplicationBuilder UseForecastVisibility(this IApplicationBuilder app) =>
        app.Use(async (http, next) =>
        {
            var db = http.RequestServices.GetRequiredService<QuinielaDbContext>();
            db.SetForecastVisibility(CanReadAllForecasts(http.User), OwnForecastUserId(http.User));
            if (http.User.Identity?.IsAuthenticated == true)
            {
                http.Response.Headers.CacheControl = "private, no-store";
            }
            await next(http);
        });

    public static AuthenticationBuilder AddQuinielaAuthorization(
        this IServiceCollection services, IConfiguration configuration, string defaultScheme)
    {
        var keyDirectory = configuration["Authentication:SharedKeyDirectory"];
        if (!string.IsNullOrWhiteSpace(keyDirectory))
        {
            services.AddDataProtection()
                .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory))
                .SetApplicationName("Quiniela");
        }

        services.AddHttpContextAccessor();
        services.AddScoped<LocalProfiles>();
        services.AddScoped<IClaimsTransformation, LocalRoleClaimsTransformation>();
        services.AddAuthorizationBuilder()
            .AddPolicy(WritePolicy, policy => policy.RequireAuthenticatedUser().RequireRole(Member, Admin))
            .AddPolicy(ForecastWritePolicy, policy => policy.RequireAuthenticatedUser().RequireAssertion(context =>
                CanReadAllForecasts(context.User) || OwnForecastUserId(context.User).HasValue))
            .AddPolicy(OwnForecastsPolicy, policy => policy.RequireAuthenticatedUser().RequireAssertion(context =>
                OwnForecastUserId(context.User).HasValue))
            .AddPolicy(AdminPolicy, policy => policy.RequireAuthenticatedUser().RequireRole(Admin));

        return services.AddAuthentication(defaultScheme).AddBearerToken();
    }
}

internal sealed class LocalRoleClaimsTransformation(LocalProfiles profiles, IHttpContextAccessor contextAccessor)
    : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true ||
            !long.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var profileId))
        {
            return principal;
        }

        var (roles, forecastUserId) = await profiles.GetAccessAsync(profileId,
            contextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None);
        var authorizedPrincipal = principal.Clone();
        var localIdentity = new ClaimsIdentity(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        if (forecastUserId is int id)
        {
            localIdentity.AddClaim(QuinielaAuthorization.ForecastOwnerClaim(id));
        }
        authorizedPrincipal.AddIdentity(localIdentity);
        return authorizedPrincipal;
    }
}
