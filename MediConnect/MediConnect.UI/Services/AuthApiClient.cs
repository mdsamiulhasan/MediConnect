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
