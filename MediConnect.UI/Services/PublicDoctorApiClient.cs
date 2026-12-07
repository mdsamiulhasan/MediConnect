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
    public async Task<PublicContentDetailVM?> GetContentAsync(long id)
    {
        using var response = await _http.GetAsync($"api/doctor-contents/{id}");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<PublicContentDetailVM>();
    }
    public string GetFileUrl(long contentId, long fileId) => new Uri(_http.BaseAddress!, $"api/doctor-contents/{contentId}/files/{fileId}").ToString();
}
