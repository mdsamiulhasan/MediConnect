using System.Text.Json.Serialization;

namespace MediConnect.UI.Models;

public sealed class HomeIndexVM
{
    public PublicDoctorVM? Doctor { get; set; }
    public List<PublicGalleryItemVM> Photos { get; set; } = new();
    public List<PublicGalleryItemVM> Videos { get; set; } = new();
    public List<MediConnect.UI.Models.Blog.BlogPostVM> Blogs { get; set; } = new();
    public List<MediConnect.UI.Models.NoticeBoard.NoticeBoardVM> Notices { get; set; } = new();
}

public sealed class PublicGalleryResponseVM
{
    [JsonPropertyName("photos")]
    public List<PublicGalleryItemVM> Photos { get; set; } = new();

    [JsonPropertyName("videos")]
    public List<PublicGalleryItemVM> Videos { get; set; } = new();
}

public sealed class PublicGalleryItemVM
{
    [JsonPropertyName("contentId")] public long ContentId { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("contentType")] public string ContentType { get; set; } = "";
    [JsonPropertyName("thumbnailPath")] public string? ThumbnailPath { get; set; }
    [JsonPropertyName("publishedAt")] public DateTime? PublishedAt { get; set; }
    [JsonPropertyName("files")] public List<PublicGalleryFileVM> Files { get; set; } = new();
}

public sealed class PublicGalleryFileVM
{
    [JsonPropertyName("fileId")] public long FileId { get; set; }
    [JsonPropertyName("contentId")] public long ContentId { get; set; }
    [JsonPropertyName("originalFileName")] public string OriginalFileName { get; set; } = "";
    [JsonPropertyName("mimeType")] public string MimeType { get; set; } = "";
    [JsonPropertyName("isPrimary")] public bool IsPrimary { get; set; }
}
