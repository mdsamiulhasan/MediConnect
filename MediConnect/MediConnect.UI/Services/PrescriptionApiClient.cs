using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediConnect.UI.Models.Prescription;

namespace MediConnect.UI.Services;

public class PrescriptionApiClient
{
    private readonly HttpClient _http; private readonly ILogger<PrescriptionApiClient> _logger;
    public PrescriptionApiClient(HttpClient http, ILogger<PrescriptionApiClient> logger) { _http = http; _logger = logger; }
    private static void AddAuth(HttpRequestMessage req, string? token) { if (!string.IsNullOrWhiteSpace(token)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); }

    public async Task<(bool Ok, List<PrescriptionVM>? Data, string? Error)> GetAllAsync(string? token)
    {
        try { using var req = new HttpRequestMessage(HttpMethod.Get, "/api/prescriptions"); AddAuth(req, token); using var res = await _http.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            return (true, await res.Content.ReadFromJsonAsync<List<PrescriptionVM>>() ?? new(), null); }
        catch (Exception ex) { _logger.LogError(ex, "GetAll prescriptions failed"); return (false, null, "Unable to load prescriptions."); }
    }
    public async Task<(bool Ok, PrescriptionVM? Data, string? Error)> GetByIdAsync(long id, string? token)
    {
        try { using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/prescriptions/{id}"); AddAuth(req, token); using var res = await _http.SendAsync(req);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return (false, null, "Prescription not found.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            return (true, await res.Content.ReadFromJsonAsync<PrescriptionVM>(), null); }
        catch (Exception ex) { _logger.LogError(ex, "Get prescription failed"); return (false, null, "Unable to load prescription."); }
    }
    public async Task<(bool Ok, string? Error)> CreateAsync(object payload, string? token)
    {
        try { using var req = new HttpRequestMessage(HttpMethod.Post, "/api/prescriptions"); AddAuth(req, token); req.Content = JsonContent.Create(payload);
            using var res = await _http.SendAsync(req); if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync(); return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body); }
        catch (Exception ex) { _logger.LogError(ex, "Create prescription failed"); return (false, "Unable to create prescription."); }
    }
}
