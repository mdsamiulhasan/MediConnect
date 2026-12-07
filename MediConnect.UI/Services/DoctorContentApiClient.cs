using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MediConnect.UI.Models.DoctorContent;

namespace MediConnect.UI.Services;

public class DoctorContentApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DoctorContentApiClient> _logger;

    public DoctorContentApiClient(HttpClient httpClient, ILogger<DoctorContentApiClient> logger)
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

    private static string BuildQuery(string? search, string? type, string? status)
    {
        var q = new List<string>();
        if (!string.IsNullOrWhiteSpace(search)) q.Add($"search={Uri.EscapeDataString(search)}");
        if (!string.IsNullOrWhiteSpace(type)) q.Add($"contentType={Uri.EscapeDataString(type)}");
        if (!string.IsNullOrWhiteSpace(status)) q.Add($"contentStatus={Uri.EscapeDataString(status)}");
        return q.Count == 0 ? string.Empty : "?" + string.Join("&", q);
    }

    public async Task<(bool Ok, List<DoctorContentVM>? Data, string? Error)> GetAllAsync(string? token, string? search = null, string? type = null, string? status = null)
    {
        return await GetListAsync("/api/doctor-contents" + BuildQuery(search, type, status), token);
    }

    public async Task<(bool Ok, List<DoctorContentVM>? Data, string? Error)> GetMyContentsAsync(string? token, string? search = null, string? type = null, string? status = null)
    {
        return await GetListAsync("/api/doctor-contents/my-contents" + BuildQuery(search, type, status), token);
    }

    private async Task<(bool Ok, List<DoctorContentVM>? Data, string? Error)> GetListAsync(string url, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<List<DoctorContentVM>>();
            return (true, data ?? new List<DoctorContentVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get doctor contents failed");
            return (false, null, "Unable to load content.");
        }
    }

    public async Task<(bool Ok, DoctorContentVM? Data, string? Error)> GetByIdAsync(long id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/doctor-contents/{id}");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.StatusCode == HttpStatusCode.NotFound) return (false, null, "Content not found.");
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<DoctorContentVM>();
            return (true, data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get content failed");
            return (false, null, "Unable to load content.");
        }
    }

    public async Task<(bool Ok, List<ContentCategoryVM>? Data, string? Error)> GetCategoriesAsync(string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/doctor-contents/categories");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, $"Request failed: {(int)res.StatusCode}");
            var data = await res.Content.ReadFromJsonAsync<List<ContentCategoryVM>>();
            return (true, data ?? new List<ContentCategoryVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get categories failed");
            return (false, null, "Unable to load categories.");
        }
    }

    public async Task<(bool Ok, ContentAccessVM? Data, string? Error)> GetAccessAsync(long id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/doctor-contents/{id}/access");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, await ReadErrorAsync(res));
            return (true, await res.Content.ReadFromJsonAsync<ContentAccessVM>(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get content access settings failed");
            return (false, null, "Unable to load content access settings.");
        }
    }

    public async Task<(bool Ok, List<ContentAccessUserOptionVM>? Data, string? Error)> GetAccessUsersAsync(long id, string? token, string? search)
    {
        try
        {
            var url = $"/api/doctor-contents/{id}/access/users";
            if (!string.IsNullOrWhiteSpace(search)) url += "?search=" + Uri.EscapeDataString(search);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, await ReadErrorAsync(res));
            return (true, await res.Content.ReadFromJsonAsync<List<ContentAccessUserOptionVM>>() ?? new(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Search content access users failed");
            return (false, null, "Unable to search active users.");
        }
    }

    public async Task<(bool Ok, List<ContentAccessRoleOptionVM>? Data, string? Error)> GetAccessRolesAsync(long id, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/doctor-contents/{id}/access/roles");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (!res.IsSuccessStatusCode) return (false, null, await ReadErrorAsync(res));
            return (true, await res.Content.ReadFromJsonAsync<List<ContentAccessRoleOptionVM>>() ?? new(), null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get content access roles failed");
            return (false, null, "Unable to load active roles.");
        }
    }

    public Task<(bool Ok, string? Error)> UpdateVisibilityAsync(long id, string? token, string visibility, string rowVersion) =>
        SendAccessAsync(HttpMethod.Put, $"/api/doctor-contents/{id}/access", token, new { visibility, rowVersion });

    public Task<(bool Ok, string? Error)> AddAccessUsersAsync(long id, string? token, List<int> userIds) =>
        SendAccessAsync(HttpMethod.Post, $"/api/doctor-contents/{id}/access/users", token, new { userIds });

    public Task<(bool Ok, string? Error)> RemoveAccessUserAsync(long id, int userId, string? token) =>
        SendAccessAsync(HttpMethod.Delete, $"/api/doctor-contents/{id}/access/users/{userId}", token);

    public Task<(bool Ok, string? Error)> AddAccessRolesAsync(long id, string? token, List<int> roleIds) =>
        SendAccessAsync(HttpMethod.Post, $"/api/doctor-contents/{id}/access/roles", token, new { roleIds });

    public Task<(bool Ok, string? Error)> RemoveAccessRoleAsync(long id, int roleId, string? token) =>
        SendAccessAsync(HttpMethod.Delete, $"/api/doctor-contents/{id}/access/roles/{roleId}", token);

    private async Task<(bool Ok, string? Error)> SendAccessAsync(HttpMethod method, string url, string? token, object? payload = null)
    {
        try
        {
            using var req = new HttpRequestMessage(method, url);
            AddAuth(req, token);
            if (payload != null) req.Content = JsonContent.Create(payload);
            using var res = await _httpClient.SendAsync(req);
            return res.IsSuccessStatusCode ? (true, null) : (false, await ReadErrorAsync(res));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update content access request failed");
            return (false, "Unable to update content access settings.");
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)response.StatusCode}" : body;
    }

    public async Task<(bool Ok, string? Error)> CreateAsync(DoctorContentEditVM model, string? token)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            void Add(string name, string? value) => content.Add(new StringContent(value ?? string.Empty), name);
            Add("Title", model.Title);
            if (model.CategoryId.HasValue) Add("CategoryId", model.CategoryId.Value.ToString());
            if (model.DoctorId.HasValue) Add("DoctorId", model.DoctorId.Value.ToString());
            Add("Description", model.Description);
            Add("ContentType", model.ContentType);
            Add("Visibility", model.Visibility);
            Add("ContentStatus", model.ContentStatus);
            Add("AllowDownload", model.AllowDownload.ToString());
            if (model.UploadFile is { Length: > 0 })
            {
                var fileContent = new StreamContent(model.UploadFile.OpenReadStream());
                fileContent.Headers.ContentType = new MediaTypeHeaderValue(model.UploadFile.ContentType ?? "application/octet-stream");
                content.Add(fileContent, "file", model.UploadFile.FileName);
            }

            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/doctor-contents") { Content = content };
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Create content failed");
            return (false, "Unable to create content.");
        }
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(long id, DoctorContentEditVM model, string? token)
    {
        try
        {
            var payload = new
            {
                title = model.Title,
                categoryId = model.CategoryId,
                description = model.Description,
                contentType = model.ContentType,
                visibility = model.Visibility,
                allowDownload = model.AllowDownload,
                rowVersion = model.RowVersion
            };
            using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/doctor-contents/{id}")
            {
                Content = JsonContent.Create(payload)
            };
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update content failed");
            return (false, "Unable to update content.");
        }
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(long id, string? token, string? rowVersion = null)
    {
        try
        {
            var url = $"/api/doctor-contents/{id}" + (string.IsNullOrWhiteSpace(rowVersion) ? string.Empty : $"?rowVersion={Uri.EscapeDataString(rowVersion)}");
            using var req = new HttpRequestMessage(HttpMethod.Delete, url);
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete content failed");
            return (false, "Unable to delete content.");
        }
    }

    public async Task<(bool Ok, string? Error)> PublishAsync(long id, string? token, string? rowVersion = null) =>
        await PatchStatusAsync(id, "publish", token, rowVersion);

    public async Task<(bool Ok, string? Error)> UnpublishAsync(long id, string? token, string? rowVersion = null) =>
        await PatchStatusAsync(id, "unpublish", token, rowVersion);

    private async Task<(bool Ok, string? Error)> PatchStatusAsync(long id, string action, string? token, string? rowVersion)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/doctor-contents/{id}/{action}")
            {
                Content = JsonContent.Create(new { rowVersion })
            };
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Patch content status failed");
            return (false, "Unable to update content status.");
        }
    }

    public async Task<(bool Ok, string? Error)> UploadFileAsync(long contentId, IFormFile file, string? token, bool isPrimary = false)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            var fileContent = new StreamContent(file.OpenReadStream());
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType ?? "application/octet-stream");
            content.Add(fileContent, "file", file.FileName);
            content.Add(new StringContent(isPrimary.ToString()), "isPrimary");
            using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/doctor-contents/{contentId}/files") { Content = content };
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Upload content file failed");
            return (false, "Unable to upload file.");
        }
    }

    public async Task<(bool Ok, string? Error)> DeleteFileAsync(long contentId, long fileId, string? token)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/doctor-contents/{contentId}/files/{fileId}");
            AddAuth(req, token);
            using var res = await _httpClient.SendAsync(req);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Request failed: {(int)res.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete content file failed");
            return (false, "Unable to delete file.");
        }
    }

    public async Task<HttpResponseMessage> OpenFileResponseAsync(long contentId, long fileId, string? token, string? range = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, $"/api/doctor-contents/{contentId}/files/{fileId}");
        AddAuth(req, token);
        if (!string.IsNullOrWhiteSpace(range)) req.Headers.Range = RangeHeaderValue.Parse(range);
        try
        {
            var response = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
            req.Dispose();
            return response;
        }
        catch
        {
            req.Dispose();
            throw;
        }
    }
}

