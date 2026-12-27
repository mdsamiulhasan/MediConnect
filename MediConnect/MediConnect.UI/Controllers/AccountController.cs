using System.Globalization;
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
    private const string ResetEmailSessionKey = "mc.pwdreset.email";
    private const string OtpExpiresAtSessionKey = "mc.pwdreset.otp_expires_at_utc_ticks";
    private const string ResendAvailableAtSessionKey = "mc.pwdreset.resend_available_at_utc_ticks";
    private const string ResetAuthTokenSessionKey = "mc.pwdreset.auth_token";
    private const string ResetAuthExpiresAtSessionKey = "mc.pwdreset.auth_expires_at_utc_ticks";

    private const int DefaultOtpExpirySeconds = 300;
    private const int DefaultResendCooldownSeconds = 60;
    private const int DefaultResetAuthExpirySeconds = 600;

    private readonly AuthApiClient _authApiClient;
    private readonly UserSessionService _userSession;
    private readonly MenuApiClient _menuApiClient;

    public AccountController(
        AuthApiClient authApiClient,
        UserSessionService userSession,
        MenuApiClient menuApiClient)
    {
        _authApiClient = authApiClient;
        _userSession = userSession;
        _menuApiClient = menuApiClient;
    }

    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        if (_userSession.IsAuthenticated)
        {
            return await RedirectAfterLoginAsync(returnUrl);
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

        return await RedirectAfterLoginAsync(returnUrl);
    }

    private async Task<IActionResult> RedirectAfterLoginAsync(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        if (_userSession.IsSuperAdmin)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        // Role-based admin users land on their first authorized menu. The dashboard remains
        // SuperAdmin-only, so assistants and other roles must not be redirected there.
        if (_userSession.Roles.Count > 0)
        {
            var menus = await _menuApiClient.GetMyMenusAsync(_userSession.GetAccessToken(), HttpContext.RequestAborted);
            if (menus.IsSuccess)
            {
                var firstUrl = FindFirstMenuUrl(menus.Menus);
                if (firstUrl != null && Url.IsLocalUrl(firstUrl)) return Redirect(firstUrl);
            }
        }

        return RedirectToAction("Index", "Home");
    }

    private static string? FindFirstMenuUrl(IEnumerable<UserMenuVM> menus)
    {
        foreach (var menu in menus.OrderBy(m => m.SortOrder).ThenBy(m => m.MenuName))
        {
            if (!string.IsNullOrWhiteSpace(menu.MenuUrl)) return menu.MenuUrl;
            var childUrl = FindFirstMenuUrl(menu.Children);
            if (childUrl != null) return childUrl;
        }
        return null;
    }


    [HttpGet]
    public IActionResult ForgotPassword()
    {
        if (_userSession.IsAuthenticated)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new ForgotPasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (success, message, expiresInSeconds, resendCooldownSeconds) =
            await _authApiClient.ForgotPasswordAsync(
                model.Email,
                HttpContext.RequestAborted);

        if (!success)
        {
            ModelState.AddModelError(
                string.Empty,
                string.IsNullOrWhiteSpace(message)
                    ? "Unable to process password reset request. Please try again later."
                    : message);

            return View(model);
        }

        ClearResetAuthorization();
        SetOtpSession(model.Email, expiresInSeconds, resendCooldownSeconds);
        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(VerifyOtp));
    }

    [HttpGet]
    public IActionResult VerifyOtp()
    {
        var email = HttpContext.Session.GetString(ResetEmailSessionKey);
        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["ErrorMessage"] = "Please enter your email address to receive a verification code.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        return View(BuildVerifyOtpViewModel(email));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyOtp(VerifyOtpViewModel model)
    {
        var email = HttpContext.Session.GetString(ResetEmailSessionKey);
        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["ErrorMessage"] = "Please enter your email address to receive a verification code.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        if (!ModelState.IsValid)
        {
            return View(BuildVerifyOtpViewModel(email, model.Otp));
        }

        var result = await _authApiClient.VerifyPasswordResetOtpAsync(
            email,
            model.Otp.Trim(),
            HttpContext.RequestAborted);

        if (!result.Success)
        {
            ModelState.AddModelError(
                string.Empty,
                string.IsNullOrWhiteSpace(result.Message)
                    ? "Invalid or expired verification code. Please try again or request a new code."
                    : result.Message);

            return View(BuildVerifyOtpViewModel(email, model.Otp));
        }

        var now = DateTime.UtcNow;
        var expiresInSeconds = result.ExpiresInSeconds > 0
            ? result.ExpiresInSeconds
            : DefaultResetAuthExpirySeconds;

        HttpContext.Session.SetString(ResetAuthTokenSessionKey, result.ResetAuthToken);
        HttpContext.Session.SetString(
            ResetAuthExpiresAtSessionKey,
            now.AddSeconds(expiresInSeconds).Ticks.ToString(CultureInfo.InvariantCulture));
        HttpContext.Session.Remove(OtpExpiresAtSessionKey);
        HttpContext.Session.Remove(ResendAvailableAtSessionKey);

        return RedirectToAction(nameof(ResetPassword));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendOtp()
    {
        var email = HttpContext.Session.GetString(ResetEmailSessionKey);
        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["ErrorMessage"] = "Please enter your email address to receive a verification code.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        var now = DateTime.UtcNow;
        var resendAvailableAt = GetSessionUtc(ResendAvailableAtSessionKey);
        if (resendAvailableAt.HasValue && resendAvailableAt.Value > now)
        {
            TempData["InfoMessage"] = "Please wait a moment before requesting another verification code.";
            return RedirectToAction(nameof(VerifyOtp));
        }

        var (success, message, expiresInSeconds, resendCooldownSeconds) =
            await _authApiClient.ForgotPasswordAsync(
                email,
                HttpContext.RequestAborted);

        if (!success)
        {
            TempData["ErrorMessage"] = string.IsNullOrWhiteSpace(message)
                ? "Unable to send a verification code right now. Please try again later."
                : message;
            return RedirectToAction(nameof(VerifyOtp));
        }

        SetOtpSession(email, expiresInSeconds, resendCooldownSeconds);
        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(VerifyOtp));
    }

    [HttpGet]
    public IActionResult ResetPassword()
    {
        var email = HttpContext.Session.GetString(ResetEmailSessionKey);
        var hasValidSession = HasValidResetAuthorization(email);
        if (!hasValidSession)
        {
            ClearResetPasswordSession();
            PrepareResetPasswordView(hasValidSession, string.Empty);
            return View(new ResetPasswordViewModel());
        }

        PrepareResetPasswordView(true, MaskEmail(email!));
        return View(new ResetPasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        var email = HttpContext.Session.GetString(ResetEmailSessionKey);
        var resetAuthToken = HttpContext.Session.GetString(ResetAuthTokenSessionKey);
        var hasValidSession = HasValidResetAuthorization(email);

        if (!hasValidSession)
        {
            ClearResetPasswordSession();
            PrepareResetPasswordView(false, string.Empty);
            ModelState.AddModelError(
                string.Empty,
                "Your password reset session is invalid or has expired. Please verify a new code.");
            return View(model);
        }

        PrepareResetPasswordView(true, MaskEmail(email!));

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (success, message) = await _authApiClient.ResetPasswordAsync(
            email!,
            resetAuthToken!,
            model.NewPassword,
            model.ConfirmNewPassword,
            HttpContext.RequestAborted);

        if (!success)
        {
            ModelState.AddModelError(
                string.Empty,
                string.IsNullOrWhiteSpace(message)
                    ? "This password reset session is invalid or has expired. Please verify a new code."
                    : message);

            return View(model);
        }

        ClearResetPasswordSession();
        _userSession.SignOut();
        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Logout()
    {
        _userSession.SignOut();
        return RedirectToAction("Index", "Home");
    }

    private void PrepareResetPasswordView(bool hasValidSession, string maskedEmail)
    {
        ViewData["HasValidResetSession"] = hasValidSession;
        ViewData["MaskedEmail"] = maskedEmail;
    }

    private bool HasValidResetAuthorization(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var resetAuthToken = HttpContext.Session.GetString(ResetAuthTokenSessionKey);
        var expiresAt = GetSessionUtc(ResetAuthExpiresAtSessionKey);
        return !string.IsNullOrWhiteSpace(resetAuthToken)
            && expiresAt.HasValue
            && expiresAt.Value > DateTime.UtcNow;
    }

    private void SetOtpSession(string email, int expiresInSeconds, int resendCooldownSeconds)
    {
        var now = DateTime.UtcNow;
        var expiry = expiresInSeconds > 0 ? expiresInSeconds : DefaultOtpExpirySeconds;
        var cooldown = resendCooldownSeconds >= 0 ? resendCooldownSeconds : DefaultResendCooldownSeconds;

        HttpContext.Session.SetString(ResetEmailSessionKey, email.Trim());
        HttpContext.Session.SetString(
            OtpExpiresAtSessionKey,
            now.AddSeconds(expiry).Ticks.ToString(CultureInfo.InvariantCulture));
        HttpContext.Session.SetString(
            ResendAvailableAtSessionKey,
            now.AddSeconds(cooldown).Ticks.ToString(CultureInfo.InvariantCulture));
    }

    private void ClearResetAuthorization()
    {
        HttpContext.Session.Remove(ResetAuthTokenSessionKey);
        HttpContext.Session.Remove(ResetAuthExpiresAtSessionKey);
    }

    private void ClearResetPasswordSession()
    {
        HttpContext.Session.Remove(ResetEmailSessionKey);
        HttpContext.Session.Remove(OtpExpiresAtSessionKey);
        HttpContext.Session.Remove(ResendAvailableAtSessionKey);
        HttpContext.Session.Remove(ResetAuthTokenSessionKey);
        HttpContext.Session.Remove(ResetAuthExpiresAtSessionKey);
    }

    private DateTime? GetSessionUtc(string key)
    {
        var raw = HttpContext.Session.GetString(key);
        if (string.IsNullOrWhiteSpace(raw)
            || !long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)
            || ticks <= DateTime.MinValue.Ticks
            || ticks > DateTime.MaxValue.Ticks)
        {
            return null;
        }

        return new DateTime(ticks, DateTimeKind.Utc);
    }

    private VerifyOtpViewModel BuildVerifyOtpViewModel(string email, string? otp = null)
    {
        var now = DateTime.UtcNow;
        var expiresAt = GetSessionUtc(OtpExpiresAtSessionKey) ?? now;
        var resendAvailableAt = GetSessionUtc(ResendAvailableAtSessionKey) ?? now;

        return new VerifyOtpViewModel
        {
            Otp = otp ?? string.Empty,
            MaskedEmail = MaskEmail(email),
            ExpiresAtUnixMs = new DateTimeOffset(expiresAt).ToUnixTimeMilliseconds(),
            ResendAvailableAtUnixMs = new DateTimeOffset(resendAvailableAt).ToUnixTimeMilliseconds(),
            IsExpired = expiresAt <= now
        };
    }

    private static string MaskEmail(string email)
    {
        var trimmed = email.Trim();
        var atIndex = trimmed.LastIndexOf('@');
        if (atIndex <= 0 || atIndex == trimmed.Length - 1)
        {
            return "***";
        }

        var localPart = trimmed[..atIndex];
        var domain = trimmed[(atIndex + 1)..];
        return $"{localPart[0]}***@{domain}";
    }
}
