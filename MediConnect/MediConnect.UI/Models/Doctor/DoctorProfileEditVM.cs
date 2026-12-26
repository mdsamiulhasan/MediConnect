using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace MediConnect.UI.Models.Doctor;

public class DoctorProfileEditVM
{
    public int? DoctorId { get; set; }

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

    public IFormFile? ProfileImageFile { get; set; }

    public IFormFile? SignatureImageFile { get; set; }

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
    [Display(Name = "Short Introduction")]
    public string? ShortIntroduction { get; set; }

    [Range(0, 80)]
    [Display(Name = "Years of Experience")]
    public int? YearsOfExperience { get; set; }

    [StringLength(500)]
    [Display(Name = "About Image Path")]
    public string? AboutImagePath { get; set; }

    [Display(Name = "About Image")]
    public IFormFile? AboutImageFile { get; set; }
}

