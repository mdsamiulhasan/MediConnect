using System.Net.Http.Headers;
namespace MediConnect.UI.Services;
public sealed class ReportsApiClient
{
    private readonly HttpClient _http;
    public ReportsApiClient(HttpClient http) => _http = http;
    public async Task<(bool Success, byte[]? Data, string? ContentType)> CsvAsync(string? token, DateOnly? from, DateOnly? to)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/reports/overview.csv?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(token)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _http.SendAsync(request);
        if (!response.IsSuccessStatusCode) return (false, null, null);
        return (true, await response.Content.ReadAsByteArrayAsync(), response.Content.Headers.ContentType?.ToString());
    }
}
