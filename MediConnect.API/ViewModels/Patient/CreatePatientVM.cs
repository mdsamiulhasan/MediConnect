using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Patient;

public class CreatePatientVM
{
    [Required]
    [StringLength(30)]
    public string PatientCode { get; set; } = string.Empty;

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

    public int? UserId { get; set; }

    public bool IsActive { get; set; } = true;
}
