using System.Text.Json;
using MediConnect.UI.Models;

namespace MediConnect.UI.Services;

public class AuthApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AuthApiClient> _logger;

    public AuthApiClient(HttpClient httpClient, ILogger<AuthApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<(bool Ok, int? UserId, string Message)> RegisterAccountAsync(object payload, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync("/api/auth/register", payload, cancellationToken);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var root = document.RootElement;
            var message = root.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "Registration failed.";
            int? id = root.TryGetProperty("data", out var data) && data.TryGetProperty("userId", out var userId) ? userId.GetInt32() : null;
            return (response.IsSuccessStatusCode, id, message);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            _logger.LogError(exception, "Role account registration request failed.");
            return (false, null, "Unable to complete account registration.");
        }
    }

    public async Task<LoginResult> LoginAsync(
        string userNameOrEmail,
        string password,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/api/auth/login",
                new { userNameOrEmail, password },
                cancellationToken);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(body))
            {
                return new LoginResult
                {
                    Message = "The authentication service returned an empty response."
                };
            }

            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            var success = root.TryGetProperty("success", out var successElement)
                && successElement.ValueKind == JsonValueKind.True;

            var message = root.TryGetProperty("message", out var messageElement)
                ? messageElement.GetString() ?? string.Empty
                : string.Empty;

            if (!success
                || !root.TryGetProperty("data", out var data)
                || data.ValueKind != JsonValueKind.Object)
            {
                return new LoginResult
                {
                    Success = false,
                    Message = string.IsNullOrWhiteSpace(message)
                        ? "Sign in failed."
                        : message
                };
            }

            return new LoginResult
            {
                Success = true,
                Message = message,
                UserId = GetInt32(data, "userId"),
                FullName = GetString(data, "fullName"),
                UserName = GetString(data, "userName"),
                Email = GetString(data, "email"),
                Roles = GetStringArray(data, "roles"),
                AccessToken = GetString(data, "accessToken"),
                RefreshToken = GetString(data, "refreshToken")
            };
        }
        catch (OperationCanceledException)
        {
            return new LoginResult { Message = "The sign-in request timed out." };
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Login API request failed.");
            return new LoginResult { Message = "Unable to reach the authentication service." };
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "Login API returned an invalid response.");
            return new LoginResult { Message = "The authentication service returned an invalid response." };
        }
    }

    public async Task<(bool Success, string Message, int ExpiresInSeconds, int ResendCooldownSeconds)> ForgotPasswordAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/api/auth/forgot-password",
                new { email },
                cancellationToken);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var message = ExtractMessage(body);

            if (response.IsSuccessStatusCode)
            {
                var (expiresInSeconds, resendCooldownSeconds) = ExtractResetTiming(body);
                return (
                    true,
                    string.IsNullOrWhiteSpace(message)
                        ? "If an account with that email exists, a 6-digit verification code has been sent."
                        : message,
                    expiresInSeconds,
                    resendCooldownSeconds);
            }

            return (
                false,
                string.IsNullOrWhiteSpace(message)
                    ? "Unable to process password reset request. Please try again later."
                    : message,
                0,
                0);
        }
        catch (OperationCanceledException)
        {
            return (false, "The password reset request timed out. Please try again.", 0, 0);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(
                "Forgot password API request failed (error type: {ErrorType}).",
                exception.GetType().Name);
            return (false, "Unable to reach the authentication service.", 0, 0);
        }
    }

    public async Task<(bool Success, string Message, string ResetAuthToken, int ExpiresInSeconds)> VerifyPasswordResetOtpAsync(
        string email,
        string otp,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/api/auth/verify-password-reset-otp",
                new { email, otp },
                cancellationToken);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var message = ExtractMessage(body);
            var resetAuthToken = string.Empty;
            var expiresInSeconds = 600;
            var successFlag = response.IsSuccessStatusCode;

            if (!string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    using var document = JsonDocument.Parse(body);
                    var root = document.RootElement;

                    if (!root.TryGetProperty("success", out var successElement)
                        || successElement.ValueKind != JsonValueKind.True)
                    {
                        successFlag = false;
                    }

                    if (root.TryGetProperty("data", out var data)
                        && data.ValueKind == JsonValueKind.Object)
                    {
                        resetAuthToken = GetString(data, "resetAuthToken");
                        var expires = GetInt32(data, "expiresInSeconds");
                        if (expires > 0)
                        {
                            expiresInSeconds = expires;
                        }
                    }
                }
                catch (JsonException)
                {
                    successFlag = false;
                }
            }
            else
            {
                successFlag = false;
            }

            if (successFlag && !string.IsNullOrWhiteSpace(resetAuthToken))
            {
                return (
                    true,
                    string.IsNullOrWhiteSpace(message) ? "Verification successful." : message,
                    resetAuthToken,
                    expiresInSeconds);
            }

            return (
                false,
                string.IsNullOrWhiteSpace(message)
                    ? "Invalid or expired verification code. Please try again or request a new code."
                    : message,
                string.Empty,
                0);
        }
        catch (OperationCanceledException)
        {
            return (false, "The verification request timed out. Please try again.", string.Empty, 0);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(
                "Verify password reset OTP API request failed (error type: {ErrorType}).",
                exception.GetType().Name);
            return (false, "Unable to reach the authentication service.", string.Empty, 0);
        }
    }

    public async Task<(bool Success, string Message)> ResetPasswordAsync(
        string email,
        string resetAuthToken,
        string newPassword,
        string confirmNewPassword,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/api/auth/reset-password",
                new { email, resetAuthToken, newPassword, confirmNewPassword },
                cancellationToken);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var message = ExtractMessage(body);

            if (response.IsSuccessStatusCode)
            {
                return (true, string.IsNullOrWhiteSpace(message)
                    ? "Your password has been reset successfully. Please sign in with your new password."
                    : message);
            }

            return (false, string.IsNullOrWhiteSpace(message)
                ? "This password reset session is invalid or has expired. Please verify a new code."
                : message);
        }
        catch (OperationCanceledException)
        {
            return (false, "The password reset request timed out. Please try again.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(
                "Reset password API request failed (error type: {ErrorType}).",
                exception.GetType().Name);
            return (false, "Unable to reach the authentication service.");
        }
    }

    private static (int ExpiresInSeconds, int ResendCooldownSeconds) ExtractResetTiming(string body)
    {
        var expiresInSeconds = 300;
        var resendCooldownSeconds = 60;

        if (string.IsNullOrWhiteSpace(body))
        {
            return (expiresInSeconds, resendCooldownSeconds);
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.TryGetProperty("data", out var data)
                && data.ValueKind == JsonValueKind.Object)
            {
                var expires = GetInt32(data, "expiresInSeconds");
                if (expires > 0)
                {
                    expiresInSeconds = expires;
                }

                if (data.TryGetProperty("resendCooldownSeconds", out var cooldownElement)
                    && cooldownElement.ValueKind == JsonValueKind.Number
                    && cooldownElement.TryGetInt32(out var cooldown)
                    && cooldown >= 0)
                {
                    resendCooldownSeconds = cooldown;
                }
            }
        }
        catch (JsonException)
        {
            // Fall back to the configured defaults.
        }

        return (expiresInSeconds, resendCooldownSeconds);
    }

    private static string ExtractMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            if (root.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.String)
            {
                var text = message.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }

            if (root.TryGetProperty("errors", out var errors)
                && errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in errors.EnumerateObject())
                {
                    if (property.Value.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var item in property.Value.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String)
                        {
                            var text = item.GetString();
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                return text;
                            }
                        }
                    }
                }
            }

            if (root.TryGetProperty("title", out var title)
                && title.ValueKind == JsonValueKind.String)
            {
                var text = title.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }
        catch (JsonException)
        {
            // Fall back to the caller's generic message.
        }

        return string.Empty;
    }

    private static string GetString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : string.Empty;
    }

    private static int GetInt32(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var number)
                ? number
                : 0;
    }

    private static List<string> GetStringArray(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return new List<string>();
        }

        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item!)
            .ToList();
    }
}
