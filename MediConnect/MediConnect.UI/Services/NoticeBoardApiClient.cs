using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediConnect.UI.Models.NoticeBoard;

namespace MediConnect.UI.Services;

public class NoticeBoardApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<NoticeBoardApiClient> _logger;

    public NoticeBoardApiClient(HttpClient http, ILogger<NoticeBoardApiClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    private static void AddAuth(HttpRequestMessage req, string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<List<NoticeBoardVM>> GetActivePublicAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/public/notice-boards");
            using var res = await _http.SendAsync(req, cancellationToken);
            if (!res.IsSuccessStatusCode)
            {
                _logger.LogWarning("Public notice boards API returned HTTP {StatusCode}.", (int)res.StatusCode);
                return new List<NoticeBoardVM>();
            }

            return await res.Content.ReadFromJsonAsync<List<NoticeBoardVM>>(cancellationToken: cancellationToken)
                ?? new List<NoticeBoardVM>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetActivePublic notice boards failed");
            return new List<NoticeBoardVM>();
        }
    }

    public async Task<(bool Ok, HttpStatusCode StatusCode, List<NoticeBoardVM>? Data, string? Error)> GetAllAsync(
        string? token,
        string? search = null,
        string? category = null,
        byte? priority = null,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(search)) query.Add("search=" + Uri.EscapeDataString(search.Trim()));
            if (!string.IsNullOrWhiteSpace(category)) query.Add("category=" + Uri.EscapeDataString(category.Trim()));
            if (priority.HasValue) query.Add("priority=" + priority.Value);
            if (!string.IsNullOrWhiteSpace(status)) query.Add("status=" + Uri.EscapeDataString(status.Trim()));

            var url = "/api/notice-boards" + (query.Count > 0 ? "?" + string.Join("&", query) : string.Empty);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            AddAuth(req, token);
            using var res = await _http.SendAsync(req, cancellationToken);
            if (!res.IsSuccessStatusCode)
                return (false, res.StatusCode, null, await ExtractErrorAsync(res, "Unable to load notices."));

            var data = await res.Content.ReadFromJsonAsync<List<NoticeBoardVM>>(cancellationToken: cancellationToken);
            return (true, res.StatusCode, data ?? new List<NoticeBoardVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAll notice boards failed");
            return (false, HttpStatusCode.ServiceUnavailable, null, "Unable to load notices.");
        }
    }

    public async Task<(bool Ok, HttpStatusCode StatusCode, NoticeBoardVM? Data, string? Error)> GetByIdAsync(
        int id,
        string? token,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/notice-boards/{id}");
            AddAuth(req, token);
            using var res = await _http.SendAsync(req, cancellationToken);
            if (!res.IsSuccessStatusCode)
                return (false, res.StatusCode, null, await ExtractErrorAsync(res, "Notice not found."));

            var data = await res.Content.ReadFromJsonAsync<NoticeBoardVM>(cancellationToken: cancellationToken);
            return (true, res.StatusCode, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get notice board {Id} failed", id);
            return (false, HttpStatusCode.ServiceUnavailable, null, "Unable to load notice.");
        }
    }

    public async Task<(bool Ok, HttpStatusCode StatusCode, int? CreatedId, string? Error)> CreateAsync(
        SaveNoticeBoardVM model,
        string? token,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/notice-boards");
            AddAuth(req, token);
            req.Content = JsonContent.Create(ToPayload(model));
            using var res = await _http.SendAsync(req, cancellationToken);
            if (!res.IsSuccessStatusCode)
                return (false, res.StatusCode, null, await ExtractErrorAsync(res, "Unable to create notice."));

            int? createdId = null;
            try
            {
                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(cancellationToken));
                if (doc.RootElement.TryGetProperty("noticeBoardId", out var idEl) && idEl.TryGetInt32(out var id))
                    createdId = id;
            }
            catch { /* non-fatal */ }

            return (true, res.StatusCode, createdId, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Create notice board failed");
            return (false, HttpStatusCode.ServiceUnavailable, null, "Unable to create notice.");
        }
    }

    public async Task<(bool Ok, HttpStatusCode StatusCode, string? Error)> UpdateAsync(
        int id,
        SaveNoticeBoardVM model,
        string? token,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/notice-boards/{id}");
            AddAuth(req, token);
            req.Content = JsonContent.Create(ToPayload(model));
            using var res = await _http.SendAsync(req, cancellationToken);
            return res.IsSuccessStatusCode
                ? (true, res.StatusCode, null)
                : (false, res.StatusCode, await ExtractErrorAsync(res, "Unable to update notice."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update notice board {Id} failed", id);
            return (false, HttpStatusCode.ServiceUnavailable, "Unable to update notice.");
        }
    }

    public async Task<(bool Ok, HttpStatusCode StatusCode, string? Error)> SetPublishedAsync(
        int id,
        bool isPublished,
        string? token,
        CancellationToken cancellationToken = default)
        => await PatchFlagAsync($"/api/notice-boards/{id}/publish", isPublished, token, "Unable to update publish status.", cancellationToken);

    public async Task<(bool Ok, HttpStatusCode StatusCode, string? Error)> SetPinnedAsync(
        int id,
        bool isPinned,
        string? token,
        CancellationToken cancellationToken = default)
        => await PatchFlagAsync($"/api/notice-boards/{id}/pin", isPinned, token, "Unable to update pin status.", cancellationToken);

    public async Task<(bool Ok, HttpStatusCode StatusCode, string? Error)> DeleteAsync(
        int id,
        string? token,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/notice-boards/{id}");
            AddAuth(req, token);
            using var res = await _http.SendAsync(req, cancellationToken);
            return res.IsSuccessStatusCode
                ? (true, res.StatusCode, null)
                : (false, res.StatusCode, await ExtractErrorAsync(res, "Unable to delete notice."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete notice board {Id} failed", id);
            return (false, HttpStatusCode.ServiceUnavailable, "Unable to delete notice.");
        }
    }

    private async Task<(bool Ok, HttpStatusCode StatusCode, string? Error)> PatchFlagAsync(
        string url,
        bool value,
        string? token,
        string fallbackError,
        CancellationToken cancellationToken)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Patch, url);
            AddAuth(req, token);
            req.Content = JsonContent.Create(new { value });
            using var res = await _http.SendAsync(req, cancellationToken);
            return res.IsSuccessStatusCode
                ? (true, res.StatusCode, null)
                : (false, res.StatusCode, await ExtractErrorAsync(res, fallbackError));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Patch {Url} failed", url);
            return (false, HttpStatusCode.ServiceUnavailable, fallbackError);
        }
    }

    private static object ToPayload(SaveNoticeBoardVM model) => new
    {
        title = model.Title,
        content = model.Content,
        category = string.IsNullOrWhiteSpace(model.Category) ? null : model.Category.Trim(),
        priority = model.Priority,
        isPinned = model.IsPinned,
        isPublished = model.IsPublished,
        publishFromUtc = ToUtc(model.PublishFromLocal),
        publishToUtc = ToUtc(model.PublishToLocal)
    };

    private static DateTime? ToUtc(DateTime? localValue)
    {
        if (!localValue.HasValue) return null;
        return localValue.Value.Kind switch
        {
            DateTimeKind.Utc => localValue.Value,
            DateTimeKind.Local => localValue.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(localValue.Value, DateTimeKind.Local).ToUniversalTime()
        };
    }

    private static async Task<string> ExtractErrorAsync(HttpResponseMessage res, string fallback)
    {
        try
        {
            var body = await res.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(body)) return $"{fallback} ({(int)res.StatusCode})";
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                return msg.GetString() ?? fallback;
            if (doc.RootElement.TryGetProperty("errors", out var errs) && errs.ValueKind == JsonValueKind.Object)
            {
                var first = errs.EnumerateObject()
                    .SelectMany(p => p.Value.ValueKind == JsonValueKind.Array ? p.Value.EnumerateArray() : Enumerable.Empty<JsonElement>())
                    .FirstOrDefault(v => v.ValueKind == JsonValueKind.String);
                if (first.ValueKind == JsonValueKind.String)
                    return first.GetString() ?? fallback;
            }
            if (doc.RootElement.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                return title.GetString() ?? fallback;
        }
        catch { /* fallback */ }
        return $"{fallback} ({(int)res.StatusCode})";
    }
}
