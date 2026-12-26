using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediConnect.UI.Models.Content;

namespace MediConnect.UI.Services;

public class WebsiteSettingApiClient
{
    private readonly HttpClient _http;
    public WebsiteSettingApiClient(HttpClient http) { _http = http; }
    private static void Auth(HttpRequestMessage req, string? token) { if (!string.IsNullOrWhiteSpace(token)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); }

    public async Task<(bool Ok, List<WebsiteSettingVM>? Data, string? Error)> GetAllAsync(string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/website-settings"); Auth(req, token);
            using var res = await _http.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            return (true, await res.Content.ReadFromJsonAsync<List<WebsiteSettingVM>>() ?? new(), null);
        }
        catch (Exception ex) { return (false, null, ex.Message); }
    }

    public async Task<(bool Ok, string? Error)> SaveAsync(WebsiteSettingVM vm, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/website-settings"); Auth(req, token);
            req.Content = JsonContent.Create(vm);
            using var res = await _http.SendAsync(req);
            var body = await res.Content.ReadFromJsonAsync<Dictionary<string, string>>();
            if (res.IsSuccessStatusCode) return (true, body != null && body.TryGetValue("message", out var m) ? m : "Saved.");
            return (false, body != null && body.TryGetValue("message", out var e) ? e : $"Request failed: {(int)res.StatusCode}");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(int id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/website-settings/{id}"); Auth(req, token);
            using var res = await _http.SendAsync(req);
            var body = await res.Content.ReadFromJsonAsync<Dictionary<string, string>>();
            if (res.IsSuccessStatusCode) return (true, body != null && body.TryGetValue("message", out var m) ? m : "Deleted.");
            return (false, body != null && body.TryGetValue("message", out var e) ? e : $"Request failed: {(int)res.StatusCode}");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }
}
