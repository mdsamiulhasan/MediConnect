using MediConnect.UI.Models;
using System.Net;
using System.Net.Http.Json;

namespace MediConnect.UI.Services;

public sealed class PublicDoctorApiClient
{
    private readonly HttpClient _http;
    public PublicDoctorApiClient(HttpClient http) => _http = http;
    public async Task<PublicDoctorPageVM?> SearchAsync(string? search, string? specialty, int page, int pageSize)
    {
        var query = $"api/public/doctors?search={Uri.EscapeDataString(search ?? "")}&specialty={Uri.EscapeDataString(specialty ?? "")}&page={page}&pageSize={pageSize}";
        using var response = await _http.GetAsync(query);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<PublicDoctorPageVM>();
    }
    public async Task<PublicDoctorVM?> GetAsync(string slug)
    {
        using var response = await _http.GetAsync($"api/public/doctors/{Uri.EscapeDataString(slug)}");
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PublicDoctorVM>();
    }

    public async Task<PublicDoctorVM?> GetSiteProfileAsync()
    {
        using var response = await _http.GetAsync("api/public/doctors/site-profile");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<PublicDoctorVM>();
    }
    public async Task<PublicContentDetailVM?> GetContentAsync(long id)
    {
        using var response = await _http.GetAsync($"api/doctor-contents/{id}");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<PublicContentDetailVM>();
    }

    public async Task<PublicGalleryResponseVM?> GetPublicGalleryAsync()
    {
        try
        {
            using var response = await _http.GetAsync("api/doctor-contents/public-gallery");
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<PublicGalleryResponseVM>();
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    public async Task<List<MediConnect.UI.Models.Blog.BlogPostVM>> GetPublishedBlogsAsync(int take = 6)
    {
        try
        {
            using var response = await _http.GetAsync($"api/blogs/published?take={take}");
            if (!response.IsSuccessStatusCode) return new();
            return await response.Content.ReadFromJsonAsync<List<MediConnect.UI.Models.Blog.BlogPostVM>>() ?? new();
        }
        catch (HttpRequestException)
        {
            return new();
        }
    }

    public async Task<MediConnect.UI.Models.Blog.BlogListPageVM?> GetBlogPageAsync(string? search, int? categoryId, int page, int pageSize)
    {
        try
        {
            var url = $"api/blogs/published?page={page}&pageSize={pageSize}";
            if (!string.IsNullOrWhiteSpace(search)) url += "&search=" + Uri.EscapeDataString(search);
            if (categoryId.HasValue && categoryId.Value > 0) url += "&categoryId=" + categoryId.Value;
            using var response = await _http.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<MediConnect.UI.Models.Blog.BlogListPageVM>();
        }
        catch (HttpRequestException) { return null; }
    }

    public async Task<List<MediConnect.UI.Models.Blog.BlogCategoryCountVM>> GetBlogCategoriesAsync()
    {
        try
        {
            using var response = await _http.GetAsync("api/blogs/categories");
            if (!response.IsSuccessStatusCode) return new();
            return await response.Content.ReadFromJsonAsync<List<MediConnect.UI.Models.Blog.BlogCategoryCountVM>>() ?? new();
        }
        catch (HttpRequestException) { return new(); }
    }

    public async Task<MediConnect.UI.Models.Blog.BlogPostVM?> GetBlogBySlugAsync(string slug)
    {
        using var response = await _http.GetAsync($"api/blogs/{Uri.EscapeDataString(slug)}");
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<MediConnect.UI.Models.Blog.BlogPostVM>();
    }

    public async Task<MediConnect.UI.Models.Blog.BlogDetailPageVM?> GetBlogDetailAsync(string slug)
    {
        try
        {
            using var response = await _http.GetAsync($"api/blogs/{Uri.EscapeDataString(slug)}/detail");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<MediConnect.UI.Models.Blog.BlogDetailPageVM>();
        }
        catch (HttpRequestException) { return null; }
    }

    public string GetFileUrl(long contentId, long fileId) => new Uri(_http.BaseAddress!, $"api/doctor-contents/{contentId}/files/{fileId}").ToString();
}
