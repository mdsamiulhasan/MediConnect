namespace MediConnect.API.ViewModels.Patient;

public class PatientProfileVM
{
    public long PatientId { get; set; }

    public string PatientCode { get; set; } = string.Empty;

    public string PatientName { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public DateTime? DateOfBirth { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public string? Address { get; set; }

    public string? EmergencyContactName { get; set; }

    public string? EmergencyContactPhone { get; set; }

    public bool IsActive { get; set; }

    public int? UserId { get; set; }

    public DateTime CreatedAt { get; set; }
}
