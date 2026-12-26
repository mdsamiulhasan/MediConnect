namespace MediConnect.UI.Models.DoctorContent;

public class DoctorContentVM
{
    public long ContentId { get; set; }
    public int DoctorId { get; set; }
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public int? BlogCategoryId { get; set; }
    public string? BlogCategoryName { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public string? Description { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public string Visibility { get; set; } = string.Empty;
    public string ContentStatus { get; set; } = string.Empty;
    public string? ThumbnailPath { get; set; }
    public bool AllowDownload { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public string? RowVersion { get; set; }
    public string? ExternalVideoUrl { get; set; }
    public int SortOrder { get; set; }
    public string? ImageAltText { get; set; }
    public int CreatedBy { get; set; }
    public List<DoctorContentFileVM> Files { get; set; } = new();
}

public class DoctorContentFileVM
{
    public long FileId { get; set; }
    public long ContentId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string? FileExtension { get; set; }
    public string MimeType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public bool IsPrimary { get; set; }
    public DateTime UploadedAt { get; set; }
}

public class ContentCategoryVM
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

