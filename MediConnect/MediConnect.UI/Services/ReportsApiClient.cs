using System.Net.Http.Headers;
namespace MediConnect.UI.Services;
public sealed class ReportsApiClient
{
    private readonly HttpClient _http;
    public ReportsApiClient(HttpClient http) => _http = http;
    public async Task<(bool Success, byte[]? Data, string? ContentType, int StatusCode)> CsvAsync(string? token, DateOnly? from, DateOnly? to, string? preset)
    {
        var query=$"api/reports/overview.csv?preset={Uri.EscapeDataString(preset??"last30")}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";
        using var request = new HttpRequestMessage(HttpMethod.Get, query);
        if (!string.IsNullOrWhiteSpace(token)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _http.SendAsync(request);
        if (!response.IsSuccessStatusCode) return (false, null, null,(int)response.StatusCode);
        return (true, await response.Content.ReadAsByteArrayAsync(), response.Content.Headers.ContentType?.ToString(),(int)response.StatusCode);
    }
}
