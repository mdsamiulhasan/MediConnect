using MediConnect.UI.Models;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
namespace MediConnect.UI.Services;
public sealed class NotificationsApiClient
{
    private readonly HttpClient _http;
    public NotificationsApiClient(HttpClient http)=>_http=http;
    private HttpRequestMessage Request(HttpMethod method,string path,string? token)
    { var request=new HttpRequestMessage(method,path); if(!string.IsNullOrWhiteSpace(token))request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token); return request; }
    public async Task<(HttpStatusCode Status,NotificationPageVM? Data)> GetAsync(string? token,int page)
    { using var request=Request(HttpMethod.Get,$"api/notifications?page={page}&pageSize=20",token); using var response=await _http.SendAsync(request); return(response.StatusCode,response.IsSuccessStatusCode?await response.Content.ReadFromJsonAsync<NotificationPageVM>():null); }

    public async Task<(HttpStatusCode Status, long UnreadCount)> GetUnreadCountAsync(string? token)
    {
        try
        {
            using var request = Request(HttpMethod.Get, "api/notifications/unread-count", token);
            using var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode) return (response.StatusCode, 0);
            var payload = await response.Content.ReadFromJsonAsync<UnreadCountResponse>();
            return (response.StatusCode, payload?.UnreadCount ?? 0);
        }
        catch
        {
            return (HttpStatusCode.ServiceUnavailable, 0);
        }
    }

    private sealed class UnreadCountResponse { public long UnreadCount { get; set; } }
    public async Task<HttpStatusCode> MarkReadAsync(string? token,long id)
    { using var request=Request(HttpMethod.Patch,$"api/notifications/{id}/read",token); using var response=await _http.SendAsync(request); return response.StatusCode; }
    public async Task<HttpStatusCode> MarkAllReadAsync(string? token)
    { using var request=Request(HttpMethod.Patch,"api/notifications/read-all",token); using var response=await _http.SendAsync(request); return response.StatusCode; }
    public async Task<HttpStatusCode> DeleteAsync(string? token,long id)
    { using var request=Request(HttpMethod.Delete,$"api/notifications/{id}",token); using var response=await _http.SendAsync(request); return response.StatusCode; }
}
