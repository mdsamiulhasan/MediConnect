namespace MediConnect.API.Models.Content;

public class ContentFile
{
    public long FileId { get; set; }
    public long ContentId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string StorageProvider { get; set; } = "Local";
    public string StorageKey { get; set; } = string.Empty;
    public string? FileExtension { get; set; }
    public string MimeType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string? FileChecksum { get; set; }
    public bool IsPrimary { get; set; }
    public int UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; }
    public bool IsDeleted { get; set; }
}
