using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models.Patient;

public class PatientEditVM
{
    public long? PatientId { get; set; }

    [StringLength(30)]
    public string? PatientCode { get; set; }

    [Required]
    [StringLength(200)]
    public string PatientName { get; set; } = string.Empty;

    [StringLength(20)]
    public string? Gender { get; set; }

    public DateTime? DateOfBirth { get; set; }

    [StringLength(25)]
    public string? Phone { get; set; }

    [EmailAddress]
    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [StringLength(150)]
    public string? EmergencyContactName { get; set; }

    [StringLength(25)]
    public string? EmergencyContactPhone { get; set; }

    public bool IsActive { get; set; } = true;

    public int? UserId { get; set; }
}
