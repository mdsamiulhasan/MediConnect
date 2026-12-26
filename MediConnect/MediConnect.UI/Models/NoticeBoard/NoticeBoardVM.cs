namespace MediConnect.UI.Models.NoticeBoard;

public class NoticeBoardVM
{
    public int NoticeBoardId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? Category { get; set; }
    public byte Priority { get; set; }
    public bool IsPinned { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? PublishFromUtc { get; set; }
    public DateTime? PublishToUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }

    public string PriorityLabel => Priority switch
    {
        2 => "Urgent",
        1 => "High",
        _ => "Normal"
    };

    public string StatusLabel
    {
        get
        {
            if (!IsPublished) return "Draft";
            var now = DateTime.UtcNow;
            if (PublishFromUtc.HasValue && PublishFromUtc.Value > now) return "Scheduled";
            if (PublishToUtc.HasValue && PublishToUtc.Value < now) return "Expired";
            return "Active";
        }
    }
}
