using System.Security.Claims;
namespace MediConnect.API.Services.Notifications;
public static class NotificationCallerIdentity
{
    public static bool TryGetUserId(ClaimsPrincipal principal,out int userId)
    {
        userId=0;
        if(principal.Identity?.IsAuthenticated!=true)return false;
        return int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier),out userId)&&userId>0;
    }
}
