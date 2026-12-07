using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Content;

public class CreateDoctorContentVM
{
    /// <summary>Only honoured for Super Admin. For Doctor role the server derives it from the JWT identity.</summary>
    public int? DoctorId { get; set; }

    public int? CategoryId { get; set; }

    [Required]
    [StringLength(250)]
    public string Title { get; set; } = string.Empty;

    [StringLength(270)]
    public string? Slug { get; set; }

    public string? Description { get; set; }

    [Required]
    [StringLength(30)]
    public string ContentType { get; set; } = "Article";

    [Required]
    [StringLength(30)]
    public string Visibility { get; set; } = "Private";

    [StringLength(30)]
    public string ContentStatus { get; set; } = "Draft";

    [StringLength(500)]
    public string? ThumbnailPath { get; set; }

    public bool AllowDownload { get; set; }
}
