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

    public string? RowVersion { get; set; }

    /// <summary>Selected doctor that should own the content (Super Admin create workflow).</summary>
    public int? DoctorId { get; set; }

    /// <summary>Active doctor profiles used to populate the Super Admin doctor dropdown.</summary>
    public List<DoctorProfileVM> Doctors { get; set; } = new();
}
