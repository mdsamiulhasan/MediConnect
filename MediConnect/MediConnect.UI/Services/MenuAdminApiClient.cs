using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediConnect.UI.Models.Menu;
using System.Net.Http.Json;
using System.Text.Json;

namespace MediConnect.UI.Services;

public class MenuAdminApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<MenuAdminApiClient> _logger;
    public MenuAdminApiClient(HttpClient http, ILogger<MenuAdminApiClient> logger) { _http = http; _logger = logger; }

    private static void AddAuth(HttpRequestMessage req, string? token)
    { if (!string.IsNullOrWhiteSpace(token)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); }

    public async Task<(bool Ok, List<MenuVM>? Data, string? Error)> GetAllAsync(string? token, bool includeInactive = true)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/menus?includeInactive={(includeInactive ? "true" : "false")}");
            AddAuth(req, token);
            using var res = await _http.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            return (true, await res.Content.ReadFromJsonAsync<List<MenuVM>>() ?? new(), null);
        }
        catch (Exception ex) { _logger.LogError(ex, "GetAll menus failed"); return (false, null, "Unable to load menus."); }
    }

    public async Task<(bool Ok, List<UserMenuGrantVM>? Data)> GetUserPermissionsAsync(int userId, string? token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/users/{userId}/menu-permissions"); AddAuth(req, token);
        using var res = await _http.SendAsync(req);
        return res.IsSuccessStatusCode ? (true, await res.Content.ReadFromJsonAsync<List<UserMenuGrantVM>>() ?? new()) : (false, null);
    }

    public async Task<bool> SaveUserPermissionsAsync(int userId, List<UserMenuGrantVM> permissions, string? token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/users/{userId}/menu-permissions") { Content = JsonContent.Create(new { permissions }) }; AddAuth(req, token);
        using var res = await _http.SendAsync(req); return res.IsSuccessStatusCode;
    }
}

public class UserMenuGrantVM { public int UserId { get; set; } public int MenuId { get; set; } public bool CanView { get; set; } public bool CanAdd { get; set; } public bool CanEdit { get; set; } public bool CanDelete { get; set; } public bool CanExport { get; set; } }
