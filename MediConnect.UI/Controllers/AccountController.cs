using MediConnect.UI.Models;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

/// <summary>
/// Minimal sign-in flow so the server can obtain an API token for the dynamic
/// menu. The token is stored in server session state, never in the browser.
/// </summary>
public class AccountController : Controller
{
    private readonly AuthApiClient _authApiClient;
    private readonly UserSessionService _userSession;

    public AccountController(
        AuthApiClient authApiClient,
        UserSessionService userSession)
    {
        _authApiClient = authApiClient;
        _userSession = userSession;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (_userSession.IsAuthenticated)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authApiClient.LoginAsync(
            model.UserNameOrEmail,
            model.Password,
            HttpContext.RequestAborted);

        if (!result.Success)
        {
            ModelState.AddModelError(
                string.Empty,
                string.IsNullOrWhiteSpace(result.Message)
                    ? "Sign in failed."
                    : result.Message);

            return View(model);
        }

        _userSession.SignIn(result);

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Logout()
    {
        _userSession.SignOut();
        return RedirectToAction("Index", "Home");
    }
}
