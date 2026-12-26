using System.ComponentModel.DataAnnotations;
using MediConnect.UI.Models.Doctor;

namespace MediConnect.UI.Models.DoctorContent;

public class DoctorContentEditVM
{
    public long? ContentId { get; set; }

    [Required]
    [StringLength(250)]
    public string Title { get; set; } = string.Empty;

    public int? CategoryId { get; set; }

    public string? Description { get; set; }

    [Required]
    public string ContentType { get; set; } = "Article";

    [Required]
    public string Visibility { get; set; } = "Private";

    public string ContentStatus { get; set; } = "Draft";

    public bool AllowDownload { get; set; }

    public IFormFile? UploadFile { get; set; }

    /// <summary>Multiple image selection for gallery upload (Create and Edit).</summary>
    public List<IFormFile> UploadFiles { get; set; } = new();

    /// <summary>Existing files shown on the Edit page so each image can be reviewed/deleted.</summary>
    public List<DoctorContentFileVM> Files { get; set; } = new();

    public string? RowVersion { get; set; }

    /// <summary>Selected doctor that should own the content (Super Admin create workflow).</summary>
    public int? DoctorId { get; set; }

    /// <summary>Active doctor profiles used to populate the Super Admin doctor dropdown.</summary>
    public List<DoctorProfileVM> Doctors { get; set; } = new();

    // Article / Blog fields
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


