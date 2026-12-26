using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediConnect.UI.Models.Appointment;

namespace MediConnect.UI.Services;

public class AppointmentApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AppointmentApiClient> _logger;

    public AppointmentApiClient(HttpClient httpClient, ILogger<AppointmentApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    private static void AddAuth(HttpRequestMessage req, string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<(bool Ok, List<AppointmentVM>? Data, string? Error)> GetAllAsync(string? token, string? status = null)
    {
        var result = await QueryInternalAsync(
            token,
            "/api/appointments",
            new AppointmentQuery { Status = status, Page = 1, PageSize = 0 });
        return (result.Ok, result.Data, result.Error);
    }

    public Task<(bool Ok, List<AppointmentVM>? Data, int TotalCount, int Page, int PageSize, string? Error)> QueryAsync(
        string? token,
        AppointmentQuery query)
        => QueryInternalAsync(token, "/api/appointments", query);

    public Task<(bool Ok, List<AppointmentVM>? Data, int TotalCount, int Page, int PageSize, string? Error)> QueryMyAppointmentsAsync(
        string? token,
        AppointmentQuery query)
        => QueryInternalAsync(token, "/api/appointments/my-appointments", query);

    private async Task<(bool Ok, List<AppointmentVM>? Data, int TotalCount, int Page, int PageSize, string? Error)> QueryInternalAsync(
        string? token,
        string path,
        AppointmentQuery query)
    {
        try
        {
            var url = BuildQueryUrl(path, query);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode)
                return (false, null, 0, query.Page, query.PageSize, await ReadApiErrorAsync(res));

            var data = await res.Content.ReadFromJsonAsync<List<AppointmentVM>>() ?? new List<AppointmentVM>();
            var total = ReadIntHeader(res, "X-Total-Count", data.Count);
            var page = ReadIntHeader(res, "X-Page", query.Page);
            var pageSize = ReadIntHeader(res, "X-Page-Size", query.PageSize);
            return (true, data, total, page, pageSize, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Query appointments failed");
            return (false, null, 0, query.Page, query.PageSize, "Unable to load appointments.");
        }
    }

    private static string BuildQueryUrl(string path, AppointmentQuery query)
    {
        var parts = new List<string>();

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                parts.Add(name + "=" + Uri.EscapeDataString(value.Trim()));
        }

        Add("status", query.Status);
        Add("dateFilter", query.Filter);
        if (string.Equals(query.Filter, "custom", StringComparison.OrdinalIgnoreCase))
        {
            if (query.FromDate.HasValue)
                Add("fromDate", query.FromDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            if (query.ToDate.HasValue)
                Add("toDate", query.ToDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        Add("search", query.Search);
        Add("sortBy", query.SortBy);
        Add("sortDir", query.SortDir);
        if (query.Page > 0)
            Add("page", query.Page.ToString(CultureInfo.InvariantCulture));
        if (query.PageSize > 0)
            Add("pageSize", query.PageSize.ToString(CultureInfo.InvariantCulture));

        return parts.Count == 0 ? path : path + "?" + string.Join("&", parts);
    }

    private static int ReadIntHeader(HttpResponseMessage response, string name, int fallback)
    {
        if (response.Headers.TryGetValues(name, out var values) &&
            int.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }
        return fallback;
    }

    private static async Task<string> ReadApiErrorAsync(HttpResponseMessage response)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync();
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("message", out var message) &&
                    message.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(message.GetString()))
                {
                    return message.GetString()!;
                }
            }
        }
        catch
        {
            // Fall back to the status code when the response body is not JSON.
        }
        return $"Request failed: {(int)response.StatusCode}";
    }

    public async Task<(bool Ok, List<AppointmentVM>? Data, string? Error)> GetMyAppointmentsAsync(string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/appointments/my-appointments");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<List<AppointmentVM>>();
            return (true, data ?? new List<AppointmentVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetMyAppointments failed");
            return (false, null, "Unable to load appointments.");
        }
    }

    public async Task<(bool Ok, AppointmentVM? Data, string? Error)> GetByIdAsync(long id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/appointments/{id}");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return (false, null, "Appointment not found.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<AppointmentVM>();
            return (true, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAppointmentById failed");
            return (false, null, "Unable to load appointment.");
        }
    }

    public async Task<(bool Ok, string? Error)> CreateAsync(object payload, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/appointments");
            AddAuth(req, token);
            req.Content = JsonContent.Create(payload);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Create appointment failed");
            return (false, "Unable to create appointment.");
        }
    }

    public async Task<(bool Ok, string? Error)> UpdateStatusAsync(long id, string status, string? notes, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/appointments/{id}/status");
            AddAuth(req, token);
            req.Content = JsonContent.Create(new { status, notes });
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update appointment status failed");
            return (false, "Unable to update appointment status.");
        }
    }
}
