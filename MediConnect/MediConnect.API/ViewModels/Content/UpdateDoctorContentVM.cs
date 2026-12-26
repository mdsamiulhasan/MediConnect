using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Content;

public class UpdateDoctorContentVM
{
    [Required]
    [StringLength(250)]
    public string Title { get; set; } = string.Empty;

    [StringLength(270)]
    public string? Slug { get; set; }

    public int? CategoryId { get; set; }

    public string? Description { get; set; }

    [Required]
    [StringLength(30)]
    public string ContentType { get; set; } = "Article";

    [Required]
    [StringLength(30)]
    public string Visibility { get; set; } = "Private";

    /// <summary>Optional. When provided, updates publication status; omit/empty preserves the existing status.</summary>
    [StringLength(30)]
    public string? ContentStatus { get; set; }

    [StringLength(500)]
    public string? ThumbnailPath { get; set; }

    public bool AllowDownload { get; set; }

    /// <summary>Base64 RowVersion from the last read; used for optimistic concurrency when supplied.</summary>
    public string? RowVersion { get; set; }

    // Article / Blog fields (used when ContentType == Article)
    public int? BlogCategoryId { get; set; }
    [StringLength(1000)]
    public string? Summary { get; set; }
    [StringLength(250)]
    public string? SeoTitle { get; set; }
    [StringLength(500)]
    public string? SeoDescription { get; set; }
    [StringLength(250)]
    public string? FeaturedImageAltText { get; set; }

    [StringLength(500)]
    public string? ExternalVideoUrl { get; set; }
    public int SortOrder { get; set; }
    [StringLength(250)]
    public string? ImageAltText { get; set; }
}


