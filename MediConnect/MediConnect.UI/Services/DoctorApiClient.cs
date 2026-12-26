using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediConnect.UI.Models.Doctor;

namespace MediConnect.UI.Services;

public class DoctorApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DoctorApiClient> _logger;

    public DoctorApiClient(HttpClient httpClient, ILogger<DoctorApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    private static void AddAuth(HttpRequestMessage req, string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    public async Task<(bool Ok, List<DoctorProfileVM>? Data, string? Error)> GetAllAsync(string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/doctors");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<List<DoctorProfileVM>>();
            return (true, data ?? new List<DoctorProfileVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAll doctors failed");
            return (false, null, "Unable to load doctors.");
        }
    }

    public async Task<(bool Ok, DoctorProfileVM? Data, string? Error)> GetMyProfileAsync(string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/doctors/my-profile");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.StatusCode == HttpStatusCode.NotFound) return (false, null, "No doctor profile found for your account.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<DoctorProfileVM>();
            return (true, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetMyProfile failed");
            return (false, null, "Unable to load profile.");
        }
    }

    public async Task<(bool Ok, DoctorProfileVM? Data, string? Error)> GetByIdAsync(int id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/doctors/{id}");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.StatusCode == HttpStatusCode.NotFound) return (false, null, "Doctor profile not found.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<DoctorProfileVM>();
            return (true, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetById failed");
            return (false, null, "Unable to load doctor profile.");
        }
    }

    public async Task<(bool Ok, string? Error)> CreateAsync(object payload, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/doctors");
            AddAuth(req, token);
            req.Content = JsonContent.Create(payload);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            var msg = body;
            try { using var doc = System.Text.Json.JsonDocument.Parse(body); if (doc.RootElement.TryGetProperty("message", out var m)) msg = m.GetString() ?? body; } catch { }
            return (false, string.IsNullOrWhiteSpace(msg) ? $"Request failed: {(int)res.StatusCode}" : msg);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Create doctor failed");
            return (false, "Unable to create doctor profile.");
        }
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, object payload, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/doctors/{id}");
            AddAuth(req, token);
            req.Content = JsonContent.Create(payload);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            var msg = body;
            try { using var doc = System.Text.Json.JsonDocument.Parse(body); if (doc.RootElement.TryGetProperty("message", out var m)) msg = m.GetString() ?? body; } catch { }
            return (false, string.IsNullOrWhiteSpace(msg) ? $"Request failed: {(int)res.StatusCode}" : msg);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update doctor failed");
            return (false, "Unable to update doctor profile.");
        }
    }

    public async Task<(bool Ok, string? Error)> SetStatusAsync(int id, bool isActive, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/doctors/{id}/status");
            AddAuth(req, token);
            req.Content = JsonContent.Create(new { isActive });
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SetStatus failed");
            return (false, "Unable to update status.");
        }
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(int id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/doctors/{id}");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            var msg = body;
            try { using var doc = System.Text.Json.JsonDocument.Parse(body); if (doc.RootElement.TryGetProperty("message", out var m)) msg = m.GetString() ?? body; } catch { }
            return (false, string.IsNullOrWhiteSpace(msg) ? $"Request failed: {(int)res.StatusCode}" : msg);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete doctor failed");
            return (false, "Unable to delete doctor profile.");
        }
    }
}
