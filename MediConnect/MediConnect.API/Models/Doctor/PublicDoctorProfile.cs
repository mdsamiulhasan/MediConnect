namespace MediConnect.API.Models.Doctor;

public sealed class PublicDoctorProfile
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
    public List<PublicDoctorContent> PublicContents { get; set; } = new();
    public List<PublicDoctorChamber> Chambers { get; set; } = new();
}

public sealed class PublicDoctorContent
{
    public long ContentId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string ContentType { get; set; } = "";
    public DateTime? PublishedAt { get; set; }
}

public sealed class PublicDoctorChamber
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string? ContactNumber { get; set; }
    public decimal? AppointmentFee { get; set; }
    public string? MapUrl { get; set; }
}

public sealed class PublicDoctorPage
{
    public IReadOnlyList<PublicDoctorProfile> Items { get; set; } = Array.Empty<PublicDoctorProfile>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int Total { get; set; }
}
