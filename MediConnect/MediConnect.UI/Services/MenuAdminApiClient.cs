using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediConnect.UI.Models.Menu;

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

    public async Task<(bool Ok, List<RoleMenuGrantVM>? Data)> GetRolePermissionsAsync(int roleId, string? token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/roles/{roleId}/menus"); AddAuth(req, token);
        using var res = await _http.SendAsync(req);
        return res.IsSuccessStatusCode ? (true, await res.Content.ReadFromJsonAsync<List<RoleMenuGrantVM>>() ?? new()) : (false, null);
    }

    public async Task<bool> SaveRolePermissionsAsync(int roleId, List<int> menuIds, string? token)
    {
        // Existing role API exposes bulk assignment. Remove deselected existing rows first,
        // then bulk assign selected menus; role authorization remains in the API.
        var (ok, existing) = await GetRolePermissionsAsync(roleId, token); if (!ok || existing == null) return false;
        foreach (var row in existing.Where(x => !menuIds.Contains(x.MenuId)))
        {
            using var del = new HttpRequestMessage(HttpMethod.Delete, $"/api/roles/{roleId}/menus/{row.MenuId}"); AddAuth(del, token);
            using var response = await _http.SendAsync(del); if (!response.IsSuccessStatusCode) return false;
        }
        foreach (var row in existing.Where(x => menuIds.Contains(x.MenuId))) menuIds.Remove(row.MenuId);
        if (menuIds.Count == 0) return true;
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/roles/{roleId}/menus/bulk") { Content = JsonContent.Create(new { menuIds, canView = true }) }; AddAuth(req, token);
        using var res = await _http.SendAsync(req); return res.IsSuccessStatusCode;
    }

    public async Task<bool> AssignRoleAsync(int userId, int roleId, string? token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/users/{userId}/roles") { Content = JsonContent.Create(roleId) }; AddAuth(req, token);
        using var res = await _http.SendAsync(req); return res.IsSuccessStatusCode;
    }
}

public class UserMenuGrantVM { public int UserId { get; set; } public int MenuId { get; set; } public bool CanView { get; set; } public bool CanAdd { get; set; } public bool CanEdit { get; set; } public bool CanDelete { get; set; } public bool CanExport { get; set; } }
public class RoleMenuGrantVM { public int RoleMenuPermissionId { get; set; } public int RoleId { get; set; } public int MenuId { get; set; } public bool CanView { get; set; } public bool CanAdd { get; set; } public bool CanEdit { get; set; } public bool CanDelete { get; set; } public bool CanExport { get; set; } }
