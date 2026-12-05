using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Quiniela.Authentication;
using Quiniela.BusinessLogic.Queries;
using Quiniela.Model;
using Quiniela.Mvc.Models;
using Quiniela.Mvc.Services;

var builder = WebApplication.CreateBuilder(args);

var authentication = builder.Services.AddQuinielaAuthorization(
    builder.Configuration, CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/account/sign-in";
        options.Cookie.Name = "__Host-Quiniela";
        options.Cookie.Path = "/";
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

var google = builder.Configuration.GetSection("Authentication:Google");
if (!string.IsNullOrWhiteSpace(google["ClientId"]) && !string.IsNullOrWhiteSpace(google["ClientSecret"]))
{
    authentication.AddGoogle(options =>
    {
        options.ClientId = google["ClientId"]!;
        options.ClientSecret = google["ClientSecret"]!;
        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.Events.OnTicketReceived = async context =>
        {
            var subject = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(subject))
            {
                context.Fail("Google did not return an account identifier.");
                return;
            }

            var name = context.Principal?.FindFirstValue(ClaimTypes.Name);
            var email = context.Principal?.FindFirstValue(ClaimTypes.Email);
            var profiles = context.HttpContext.RequestServices.GetRequiredService<LocalProfiles>();
            var profileId = await profiles.SignInAsync(context.Scheme.Name, subject, name, email,
                context.HttpContext.RequestAborted);

            var identity = new ClaimsIdentity(CookieAuthenticationDefaults.AuthenticationScheme);
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, profileId.ToString(CultureInfo.InvariantCulture)));
            identity.AddClaim(new Claim(ClaimTypes.Name, name ?? email ?? "Google user"));
            context.Principal = new ClaimsPrincipal(identity);
        };
    });
}

// Add services to the container.
builder.Services.AddControllersWithViews(options => options.Filters.Add<ApiConnectionExceptionFilter>())
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

var matchesApiBaseUrl = builder.Configuration["Api:BaseUrl"];
if (!Uri.TryCreate(matchesApiBaseUrl, UriKind.Absolute, out var matchesApiUri))
{
    throw new InvalidOperationException("Configuration value 'Api:BaseUrl' must be an absolute URI.");
}

builder.Services.AddTransient<ApiAuthenticationHandler>();
builder.Services.AddScoped<MatchJsonStatsQueryBusinessLogic>();
builder.Services.AddScoped<SportJsonValueQueryBusinessLogic>();
builder.Services.AddOptions<JsonStatsQueryOptions>()
    .BindConfiguration("JsonStatsQuery")
    .Validate(options => options.MaxDateRangeDays >= 1 && options.MaxPageSize >= JsonStatsQueryOptions.DefaultPageSize,
        "The JSON stats date range must allow at least one day and the page size limit must allow the default page size.")
    .ValidateOnStart();
builder.Services.AddHttpClient<MatchesApiClient>(client =>
{
    client.BaseAddress = matchesApiUri;
}).AddHttpMessageHandler<ApiAuthenticationHandler>();
builder.Services.AddHttpClient<ForecastsChartApiClient>(client =>
{
    client.BaseAddress = matchesApiUri;
}).AddHttpMessageHandler<ApiAuthenticationHandler>();

var connectionString = builder.Configuration.GetConnectionString("MySecretPostgresConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'MySecretPostgresConnection' is not configured.");
}

builder.Services.AddDbContext<QuinielaDbContext>(
    options => options.UseQuinielaPostgres(connectionString));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseForecastVisibility();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Quiniela}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
