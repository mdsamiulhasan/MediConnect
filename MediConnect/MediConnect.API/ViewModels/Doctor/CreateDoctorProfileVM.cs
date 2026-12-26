using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Doctor;

public class CreateDoctorProfileVM
{
    public int? UserId { get; set; }

    [Required]
    [StringLength(200)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(220)]
    public string? Slug { get; set; }

    [StringLength(200)]
    public string? Designation { get; set; }

    [StringLength(200)]
    public string? PrimarySpecialty { get; set; }

    public string? Biography { get; set; }

    [StringLength(500)]
    public string? ProfileImagePath { get; set; }

    [StringLength(500)]
    public string? SignatureImagePath { get; set; }

    [EmailAddress]
    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(25)]
    public string? Phone { get; set; }

    [StringLength(300)]
    public string? WebsiteUrl { get; set; }

    [StringLength(300)]
    public string? FacebookUrl { get; set; }

    [StringLength(300)]
    public string? LinkedInUrl { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsPublic { get; set; } = true;

    [StringLength(600)]
    public string? ShortIntroduction { get; set; }

    [Range(0, 80)]
    public int? YearsOfExperience { get; set; }

    [StringLength(500)]
    public string? AboutImagePath { get; set; }
}
