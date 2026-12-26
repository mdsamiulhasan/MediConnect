using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediConnect.UI.Models.Appointment;

namespace MediConnect.UI.Services;

public class AppointmentRequestApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AppointmentRequestApiClient> _logger;

    public AppointmentRequestApiClient(HttpClient httpClient, ILogger<AppointmentRequestApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    private static void AddAuth(HttpRequestMessage req, string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<(bool Ok, List<AppointmentRequestVM>? Data, string? Error)> GetAllAsync(string? token, string? status = null, string? search = null, DateTime? fromDate = null, DateTime? toDate = null)
    {
        try
        {
            var url = "/api/appointment-requests";
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(status)) query.Add("status=" + Uri.EscapeDataString(status));
            if (!string.IsNullOrWhiteSpace(search)) query.Add("search=" + Uri.EscapeDataString(search));
            if (fromDate.HasValue) query.Add("fromDate=" + Uri.EscapeDataString(fromDate.Value.ToString("yyyy-MM-dd")));
            if (toDate.HasValue) query.Add("toDate=" + Uri.EscapeDataString(toDate.Value.ToString("yyyy-MM-dd")));
            if (query.Count > 0) url += "?" + string.Join("&", query);

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<List<AppointmentRequestVM>>();
            return (true, data ?? new List<AppointmentRequestVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAll appointment requests failed");
            return (false, null, "Unable to load appointment requests.");
        }
    }

    public async Task<(bool Ok, AppointmentRequestVM? Data, string? Error)> GetByIdAsync(long id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/appointment-requests/{id}");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return (false, null, "Appointment request not found.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<AppointmentRequestVM>();
            return (true, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get appointment request failed");
            return (false, null, "Unable to load appointment request.");
        }
    }

    public async Task<(bool Ok, string? Error)> UpdateStatusAsync(long id, string status, string? adminNotes, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/appointment-requests/{id}/status");
            AddAuth(req, token);
            req.Content = JsonContent.Create(new { status, adminNotes });
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update appointment request status failed");
            return (false, "Unable to update appointment request.");
        }
    }

    public async Task<(bool Ok, string? Message, int Confirmed, int Skipped, int Failed)> BulkConfirmAsync(List<long> ids, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/appointment-requests/bulk-confirm");
            AddAuth(req, token);
            req.Content = JsonContent.Create(new { ids });
            using var res = await _httpClient.SendAsync(req);
            var body = await res.Content.ReadFromJsonAsync<Dictionary<string, object>>();
            string? message = null;
            int confirmed = 0, skipped = 0, failed = 0;
            if (body != null)
            {
                if (body.TryGetValue("message", out var m)) message = m?.ToString();
                if (body.TryGetValue("confirmed", out var c)) confirmed = Convert.ToInt32(c?.ToString());
                if (body.TryGetValue("skipped", out var s)) skipped = Convert.ToInt32(s?.ToString());
                if (body.TryGetValue("failed", out var f)) failed = Convert.ToInt32(f?.ToString());
            }
            if (res.IsSuccessStatusCode) return (true, message ?? "Bulk confirmation completed.", confirmed, skipped, failed);
            return (false, message ?? $"Request failed: {(int)res.StatusCode}", confirmed, skipped, failed);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bulk confirm appointment requests failed");
            return (false, "Unable to confirm selected appointment requests.", 0, 0, 0);
        }
    }

    public async Task<(bool Ok, string? Error)> SubmitPublicAsync(object payload)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/public/appointment-request");
            req.Content = JsonContent.Create(payload);
            using var res = await _httpClient.SendAsync(req);
            var body = await res.Content.ReadFromJsonAsync<Dictionary<string, string>>();
            if (res.IsSuccessStatusCode) return (true, body != null && body.TryGetValue("message", out var m) ? m : null);
            return (false, body != null && body.TryGetValue("message", out var err) ? err : $"Request failed: {(int)res.StatusCode}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Public appointment request submit failed");
            return (false, "Unable to submit appointment request.");
        }
    }
}
