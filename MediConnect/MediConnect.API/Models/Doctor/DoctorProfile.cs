namespace MediConnect.API.Models.Doctor;

public class DoctorProfile
{
    public int DoctorId { get; set; }

    public int? UserId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string? Slug { get; set; }

    public string? Designation { get; set; }

    public string? PrimarySpecialty { get; set; }

    public string? Biography { get; set; }

    public string? ProfileImagePath { get; set; }

    public string? SignatureImagePath { get; set; }

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? WebsiteUrl { get; set; }

    public string? FacebookUrl { get; set; }

    public string? LinkedInUrl { get; set; }

    public bool IsActive { get; set; }

    public bool IsPublic { get; set; } = true;

    public string? ShortIntroduction { get; set; }

    public int? YearsOfExperience { get; set; }

    public string? AboutImagePath { get; set; }

    public DateTime CreatedAt { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime? ModifiedAt { get; set; }

    public int? ModifiedBy { get; set; }
}
