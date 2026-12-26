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
}
