using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using MediConnect.UI.Models.Dashboard;

namespace MediConnect.UI.Services;

public sealed class DashboardApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DashboardApiClient> _logger;

    public DashboardApiClient(HttpClient httpClient, ILogger<DashboardApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<(HttpStatusCode? StatusCode, DashboardOverviewVM? Data, string? Error)> GetOverviewAsync(
        string? accessToken, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
            return (HttpStatusCode.Unauthorized, null, "Your session has expired. Please sign in again.");

        try
        {
            var url = $"/api/dashboard/overview?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var message = response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "Your session has expired. Please sign in again.",
                    HttpStatusCode.Forbidden => "You do not have permission to view the Admin Dashboard.",
                    _ => "Dashboard data is temporarily unavailable."
                };
                return (response.StatusCode, null, message);
            }

            var data = await response.Content.ReadFromJsonAsync<DashboardOverviewVM>(cancellationToken: cancellationToken);
            return data == null
                ? (HttpStatusCode.InternalServerError, null, "The dashboard returned an empty response.")
                : (response.StatusCode, data, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, null, "The dashboard request timed out. Please try again.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Dashboard API request failed.");
            return (null, null, "Dashboard data is temporarily unavailable.");
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "Dashboard API returned an invalid response.");
            return (null, null, "Dashboard data could not be read.");
        }
    }
}
