namespace MediConnect.UI.Models;
public sealed class NotificationPageVM
{
    public List<NotificationVM> Items { get; set; } = new();
    public long UnreadCount { get; set; }
    public long Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
public sealed class NotificationVM
{
    public long NotificationId { get; set; }
    public string NotificationType { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? RelatedEntityType { get; set; }
    public long? RelatedEntityId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}
