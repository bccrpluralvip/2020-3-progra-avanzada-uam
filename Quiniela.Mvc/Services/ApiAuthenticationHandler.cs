using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.Extensions.Options;

namespace Quiniela.Mvc.Services;

public sealed class ApiAuthenticationHandler(
    IHttpContextAccessor contextAccessor, IOptionsMonitor<BearerTokenOptions> tokenOptions) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var user = contextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated == true && user.FindFirst(ClaimTypes.NameIdentifier) is { } profileId)
        {
            var uri = request.RequestUri!;
            if (uri.Scheme != Uri.UriSchemeHttps && !(uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp))
            {
                throw new InvalidOperationException("Authenticated API requests require HTTPS for non-loopback addresses.");
            }

            var scheme = BearerTokenDefaults.AuthenticationScheme;
            var identity = new ClaimsIdentity([profileId], scheme);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), new AuthenticationProperties
            {
                ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(1)
            }, scheme);
            var token = tokenOptions.Get(scheme).BearerTokenProtector.Protect(ticket);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new ApiConnectionException(StatusCodes.Status503ServiceUnavailable,
                "The Quiniela API could not be reached. Check that Quiniela.Api is running and that Api:BaseUrl points to it.", exception);
        }
        catch (OperationCanceledException exception) when (contextAccessor.HttpContext is { RequestAborted.IsCancellationRequested: false })
        {
            throw new ApiConnectionException(StatusCodes.Status504GatewayTimeout,
                "The Quiniela API took too long to respond. Try again shortly.", exception);
        }

        if ((int)response.StatusCode >= 500)
        {
            using (response)
            {
                if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
                {
                    throw new ApiConnectionException(StatusCodes.Status503ServiceUnavailable,
                        "The Quiniela API is temporarily unavailable. Check its PostgreSQL connection and logs.");
                }

                throw new ApiConnectionException(StatusCodes.Status502BadGateway,
                    $"The Quiniela API returned HTTP {(int)response.StatusCode}. Check the API logs for details.");
            }
        }

        return response;
    }
}
