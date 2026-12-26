using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediConnect.UI.Models.Contact;

namespace MediConnect.UI.Services;

public class ContactMessageApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ContactMessageApiClient> _logger;

    public ContactMessageApiClient(HttpClient httpClient, ILogger<ContactMessageApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    private static void AddAuth(HttpRequestMessage req, string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<(bool Ok, List<ContactMessageVM>? Data, string? Error)> GetAllAsync(string? token, string? search = null, DateTime? fromDate = null, DateTime? toDate = null, bool? isRead = null)
    {
        try
        {
            var url = "/api/contact-messages";
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(search)) query.Add("search=" + Uri.EscapeDataString(search));
            if (fromDate.HasValue) query.Add("fromDate=" + Uri.EscapeDataString(fromDate.Value.ToString("yyyy-MM-dd")));
            if (toDate.HasValue) query.Add("toDate=" + Uri.EscapeDataString(toDate.Value.ToString("yyyy-MM-dd")));
            if (isRead.HasValue) query.Add("isRead=" + (isRead.Value ? "true" : "false"));
            if (query.Count > 0) url += "?" + string.Join("&", query);

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<List<ContactMessageVM>>();
            return (true, data ?? new List<ContactMessageVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAll contact messages failed");
            return (false, null, "Unable to load contact messages.");
        }
    }

    public async Task<(bool Ok, ContactMessageVM? Data, string? Error)> GetByIdAsync(long id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/contact-messages/{id}");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return (false, null, "Contact message not found.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<ContactMessageVM>();
            return (true, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get contact message failed");
            return (false, null, "Unable to load contact message.");
        }
    }

    public async Task<(bool Ok, string? Error)> SetReadStatusAsync(long id, bool isRead, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/contact-messages/{id}/read-status");
            AddAuth(req, token);
            req.Content = JsonContent.Create(new { isRead });
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            var msg = body;
            try { using var doc = System.Text.Json.JsonDocument.Parse(body); if (doc.RootElement.TryGetProperty("message", out var m)) msg = m.GetString() ?? body; } catch { }
            return (false, string.IsNullOrWhiteSpace(msg) ? $"Request failed: {(int)res.StatusCode}" : msg);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Set contact message read status failed");
            return (false, "Unable to update message status.");
        }
    }
}
