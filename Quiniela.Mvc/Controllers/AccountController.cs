using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Quiniela.Mvc.Controllers;

[Route("account")]
public sealed class AccountController(IAuthenticationSchemeProvider schemes) : Controller
{
    [HttpGet("sign-in")]
    public async Task<IActionResult> SignIn(string? returnUrl)
    {
        ViewData["GoogleEnabled"] = await schemes.GetSchemeAsync("Google") is not null;
        return View(model: returnUrl);
    }

    [HttpPost("sign-in")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BeginSignIn(string? returnUrl)
    {
        if (await schemes.GetSchemeAsync("Google") is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        if (!Request.IsHttps)
        {
            return BadRequest("Google sign-in requires HTTPS.");
        }

        return Challenge(new AuthenticationProperties
        {
            RedirectUri = Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/")
        }, "Google");
    }

    [HttpPost("sign-out")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EndSession()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return LocalRedirect(Url.Content("~/"));
    }
}
