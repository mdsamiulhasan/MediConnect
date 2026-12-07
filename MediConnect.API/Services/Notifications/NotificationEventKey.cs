namespace MediConnect.API.Services.Notifications;
public static class NotificationEventKey
{
    public static string For(string eventType,long entityId,int recipientId,string? qualifier=null)
        => $"{eventType}:{entityId}:{qualifier ?? "event"}:user:{recipientId}";
}
