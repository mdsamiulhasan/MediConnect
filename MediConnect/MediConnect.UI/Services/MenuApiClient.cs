using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediConnect.UI.Models;

namespace MediConnect.UI.Services;

public enum MenuApiStatus
{
    Success,
    NotAuthenticated,
    Unauthorized,
    Forbidden,
    Failed
}

public class MenuApiResult
{
    public bool IsSuccess => Status == MenuApiStatus.Success;

    public bool IsAuthenticated { get; init; }

    public MenuApiStatus Status { get; init; }

    public string? ErrorMessage { get; init; }

    public List<UserMenuVM> Menus { get; init; } = new();

    public static MenuApiResult Ok(List<UserMenuVM> menus) => new()
    {
        Status = MenuApiStatus.Success,
        IsAuthenticated = true,
        Menus = menus
    };

    public static MenuApiResult NotAuthenticated() => new()
    {
        Status = MenuApiStatus.NotAuthenticated,
        IsAuthenticated = false
    };

    public static MenuApiResult Unauthorized() => new()
    {
        Status = MenuApiStatus.Unauthorized,
        IsAuthenticated = false,
        ErrorMessage = "Your session has expired. Please sign in again."
    };

    public static MenuApiResult Forbidden() => new()
    {
        Status = MenuApiStatus.Forbidden,
        IsAuthenticated = true,
        ErrorMessage = "You do not have access to navigation."
    };

    public static MenuApiResult Failed(string message) => new()
    {
        Status = MenuApiStatus.Failed,
        IsAuthenticated = true,
        ErrorMessage = message
    };
}

/// <summary>
/// Server-side client for GET /api/menus/my. The access token is sent from
/// server session state and is never exposed to the browser.
/// </summary>
public class MenuApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<MenuApiClient> _logger;

    public MenuApiClient(HttpClient httpClient, ILogger<MenuApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<MenuApiResult> GetMyMenusAsync(string? accessToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return MenuApiResult.NotAuthenticated();
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/menus/my");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await _httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return MenuApiResult.Unauthorized();
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                return MenuApiResult.Forbidden();
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Menu API returned HTTP {StatusCode}.",
                    (int)response.StatusCode);

                return MenuApiResult.Failed("Navigation is temporarily unavailable.");
            }

            var menus = await response.Content.ReadFromJsonAsync<List<UserMenuVM>>(
                cancellationToken: cancellationToken);

            return MenuApiResult.Ok(menus ?? new List<UserMenuVM>());
        }
        catch (OperationCanceledException)
        {
            return MenuApiResult.Failed("Navigation request timed out.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Menu API request failed.");
            return MenuApiResult.Failed("Navigation is temporarily unavailable.");
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "Menu API returned an invalid response.");
            return MenuApiResult.Failed("Navigation is temporarily unavailable.");
        }
    }

    public async Task<(MenuApiStatus Status, UserMenuVM? Permissions)> GetMyMenuPermissionsAsync(
        string menuCode, string? accessToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken)) return (MenuApiStatus.NotAuthenticated, null);
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get, $"/api/menus/code/{Uri.EscapeDataString(menuCode)}/permissions/me");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized) return (MenuApiStatus.Unauthorized, null);
            if (response.StatusCode == HttpStatusCode.Forbidden) return (MenuApiStatus.Forbidden, null);
            if (!response.IsSuccessStatusCode) return (MenuApiStatus.Failed, null);
            var permissions = await response.Content.ReadFromJsonAsync<UserMenuVM>(cancellationToken: cancellationToken);
            return permissions == null ? (MenuApiStatus.Failed, null) : (MenuApiStatus.Success, permissions);
        }
        catch (OperationCanceledException) { return (MenuApiStatus.Failed, null); }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Menu permission API request failed.");
            return (MenuApiStatus.Failed, null);
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "Menu permission API returned an invalid response.");
            return (MenuApiStatus.Failed, null);
        }
    }
}
