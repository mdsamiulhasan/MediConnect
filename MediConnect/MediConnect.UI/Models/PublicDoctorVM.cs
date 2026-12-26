namespace MediConnect.UI.Models;

public sealed class PublicDoctorVM
{
    public int DoctorId { get; set; }
    public string? Slug { get; set; }
    public string FullName { get; set; } = "";
    public string? Designation { get; set; }
    public string? PrimarySpecialty { get; set; }
    public string? Biography { get; set; }
    public string? ProfileImagePath { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? FacebookUrl { get; set; }
    public string? LinkedInUrl { get; set; }
    public string? ShortIntroduction { get; set; }
    public int? YearsOfExperience { get; set; }
    public string? AboutImagePath { get; set; }
    public List<string> Qualifications { get; set; } = new();
    public List<string> Specializations { get; set; } = new();
    public List<string> Experiences { get; set; } = new();
    public List<string> Trainings { get; set; } = new();
    public List<string> Awards { get; set; } = new();
    public List<string> Services { get; set; } = new();
    public List<string> Schedules { get; set; } = new();
    public List<PublicChamberVM> Chambers { get; set; } = new();
    public List<PublicDoctorContentVM> PublicContents { get; set; } = new();
}
public sealed class PublicDoctorContentVM
{
    public long ContentId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string ContentType { get; set; } = "";
    public string? ThumbnailPath { get; set; }
    public DateTime? PublishedAt { get; set; }
}
public sealed class PublicContentDetailVM
{
    public long ContentId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string ContentType { get; set; } = "";
    public List<PublicContentFileVM> Files { get; set; } = new();
}
public sealed class PublicContentFileVM
{
    public long FileId { get; set; }
    public string OriginalFileName { get; set; } = "";
}
public sealed class PublicChamberVM
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string? ContactNumber { get; set; }
    public decimal? AppointmentFee { get; set; }
    public string? MapUrl { get; set; }
}
public sealed class PublicDoctorPageVM
{
    public List<PublicDoctorVM> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int Total { get; set; }
}
