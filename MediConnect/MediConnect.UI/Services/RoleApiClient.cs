using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediConnect.UI.Models.Role;

namespace MediConnect.UI.Services;

public class RoleApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<RoleApiClient> _logger;
    public RoleApiClient(HttpClient http, ILogger<RoleApiClient> logger) { _http = http; _logger = logger; }

    private static void AddAuth(HttpRequestMessage req, string? token)
    { if (!string.IsNullOrWhiteSpace(token)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); }

    public async Task<(bool Ok, List<RoleVM>? Data, string? Error)> GetAllAsync(string? token, bool includeInactive = true)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/roles?includeInactive={(includeInactive ? "true" : "false")}");
            AddAuth(req, token);
            using var res = await _http.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            return (true, await res.Content.ReadFromJsonAsync<List<RoleVM>>() ?? new(), null);
        }
        catch (Exception ex) { _logger.LogError(ex, "GetAll roles failed"); return (false, null, "Unable to load roles."); }
    }

    public async Task<(bool Ok, RoleVM? Data, string? Error)> GetByIdAsync(int id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/roles/{id}");
            AddAuth(req, token);
            using var res = await _http.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            return (true, await res.Content.ReadFromJsonAsync<RoleVM>(), null);
        }
        catch (Exception ex) { _logger.LogError(ex, "Get role failed"); return (false, null, "Unable to load role."); }
    }

    public async Task<(bool Ok, string? Error)> CreateAsync(object payload, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/roles"); AddAuth(req, token); req.Content = JsonContent.Create(payload);
            using var res = await _http.SendAsync(req); if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync(); return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex) { _logger.LogError(ex, "Create role failed"); return (false, "Unable to create role."); }
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, object payload, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/roles/{id}"); AddAuth(req, token); req.Content = JsonContent.Create(payload);
            using var res = await _http.SendAsync(req); if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync(); return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex) { _logger.LogError(ex, "Update role failed"); return (false, "Unable to update role."); }
    }

    public async Task<(bool Ok, string? Error)> SetStatusAsync(int id, bool isActive, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/roles/{id}/status"); AddAuth(req, token); req.Content = JsonContent.Create(new { isActive });
            using var res = await _http.SendAsync(req); if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync(); return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex) { _logger.LogError(ex, "Set role status failed"); return (false, "Unable to update role status."); }
    }
}
