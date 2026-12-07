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

    [StringLength(500)]
    public string? ThumbnailPath { get; set; }

    public bool AllowDownload { get; set; }

    /// <summary>Base64 RowVersion from the last read; used for optimistic concurrency when supplied.</summary>
    public string? RowVersion { get; set; }
}
