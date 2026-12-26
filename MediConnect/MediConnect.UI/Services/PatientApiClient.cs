using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediConnect.UI.Models.Patient;

namespace MediConnect.UI.Services;

public class PatientApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<PatientApiClient> _logger;

    public PatientApiClient(HttpClient httpClient, ILogger<PatientApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    private static void AddAuth(HttpRequestMessage req, string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<(bool Ok, List<PatientProfileVM>? Data, string? Error)> GetAllAsync(string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/patients");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<List<PatientProfileVM>>();
            return (true, data ?? new List<PatientProfileVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAll patients failed");
            return (false, null, "Unable to load patients.");
        }
    }

    public async Task<(bool Ok, PatientProfileVM? Data, string? Error)> GetMyProfileAsync(string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/patients/my-profile");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return (false, null, "No patient profile found.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<PatientProfileVM>();
            return (true, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetMyProfile failed");
            return (false, null, "Unable to load profile.");
        }
    }

    public async Task<(bool Ok, PatientProfileVM? Data, string? Error)> GetByIdAsync(long id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/patients/{id}");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return (false, null, "Patient not found.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<PatientProfileVM>();
            return (true, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetById failed");
            return (false, null, "Unable to load patient.");
        }
    }

    public async Task<(bool Ok, string? Error)> CreateAsync(object payload, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/patients");
            AddAuth(req, token);
            req.Content = JsonContent.Create(payload);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Create patient failed");
            return (false, "Unable to create patient.");
        }
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(long id, object payload, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/patients/{id}");
            AddAuth(req, token);
            req.Content = JsonContent.Create(payload);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update patient failed");
            return (false, "Unable to update patient.");
        }
    }

    public async Task<(bool Ok, string? Error)> UpdateMyProfileAsync(object payload, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Put, "/api/patients/my-profile");
            AddAuth(req, token);
            req.Content = JsonContent.Create(payload);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UpdateMyProfile failed");
            return (false, "Unable to update profile.");
        }
    }

    public async Task<(bool Ok, string? Error)> SetStatusAsync(long id, bool isActive, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/patients/{id}/status");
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
}
