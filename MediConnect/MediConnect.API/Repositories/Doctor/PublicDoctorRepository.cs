using MediConnect.API.Data;
using MediConnect.API.Models.Doctor;
using Microsoft.Data.SqlClient;
using System.Data;

namespace MediConnect.API.Repositories.Doctor;

public sealed class PublicDoctorRepository
{
    private readonly DbConnectionFactory _factory;
    public PublicDoctorRepository(DbConnectionFactory factory) => _factory = factory;

    public async Task<PublicDoctorPage> SearchAsync(string? search, string? specialty, int page, int pageSize)
    {
        var items = new List<PublicDoctorProfile>();
        var pattern = string.IsNullOrWhiteSpace(search) ? null : "%" + EscapeLike(search.Trim()) + "%";
        var specialtyPattern = string.IsNullOrWhiteSpace(specialty) ? null : "%" + EscapeLike(specialty.Trim()) + "%";
        using var connection = _factory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT DISTINCT d.DoctorId, d.Slug, d.FullName, d.Designation, d.PrimarySpecialty, d.ProfileImagePath,d.IsActive,d.IsPublic,
       (SELECT STRING_AGG(q.Degree, N' | ') FROM dbo.DoctorQualifications q WHERE q.DoctorId=d.DoctorId) Qualifications
FROM dbo.DoctorProfiles d
WHERE d.IsActive=1 AND d.IsPublic=1
AND (@Search IS NULL OR d.FullName LIKE @Search ESCAPE N'~' OR d.Designation LIKE @Search ESCAPE N'~'
 OR d.PrimarySpecialty LIKE @Search ESCAPE N'~' OR EXISTS(SELECT 1 FROM dbo.DoctorQualifications q WHERE q.DoctorId=d.DoctorId AND q.Degree LIKE @Search ESCAPE N'~'))
AND (@Specialty IS NULL OR d.PrimarySpecialty LIKE @Specialty ESCAPE N'~' OR EXISTS(SELECT 1 FROM dbo.DoctorSpecializations s WHERE s.DoctorId=d.DoctorId AND s.SpecializationName LIKE @Specialty ESCAPE N'~'))
ORDER BY d.FullName OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
SELECT COUNT(DISTINCT d.DoctorId) FROM dbo.DoctorProfiles d
WHERE d.IsActive=1 AND d.IsPublic=1 AND (@Search IS NULL OR d.FullName LIKE @Search ESCAPE N'~' OR d.Designation LIKE @Search ESCAPE N'~'
 OR d.PrimarySpecialty LIKE @Search ESCAPE N'~' OR EXISTS(SELECT 1 FROM dbo.DoctorQualifications q WHERE q.DoctorId=d.DoctorId AND q.Degree LIKE @Search ESCAPE N'~'))
AND (@Specialty IS NULL OR d.PrimarySpecialty LIKE @Specialty ESCAPE N'~' OR EXISTS(SELECT 1 FROM dbo.DoctorSpecializations s WHERE s.DoctorId=d.DoctorId AND s.SpecializationName LIKE @Specialty ESCAPE N'~'));", connection);
        AddFilterParameters(command, pattern, specialtyPattern, page, pageSize);
        using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync()) items.Add(new PublicDoctorProfile
            {
                DoctorId = reader.GetInt32(0), Slug = reader.IsDBNull(1) ? null : reader.GetString(1),
                FullName = reader.GetString(2), Designation = reader.IsDBNull(3) ? null : reader.GetString(3),
                PrimarySpecialty = reader.IsDBNull(4) ? null : reader.GetString(4),
                ProfileImagePath = MediConnect.API.Services.Doctor.PublicDoctorVisibilityPolicy.SafeImageReference(reader.IsDBNull(5) ? null : reader.GetString(5)),
                Qualifications = reader.IsDBNull(8) ? new() : reader.GetString(8).Split(" | ").ToList()
            });
            await reader.NextResultAsync();
            var total = await reader.ReadAsync() ? reader.GetInt32(0) : 0;
            return new PublicDoctorPage { Items = items, Page = page, PageSize = pageSize, Total = total };
        }
    }

    public async Task<PublicDoctorProfile?> GetAsync(string slug)
    {
        using var connection = _factory.GetConnection();
        await connection.OpenAsync();
        var parsedId = 0;
        var usesId = slug.StartsWith("id-", StringComparison.Ordinal) && int.TryParse(slug.AsSpan(3), out parsedId) && parsedId > 0;
        using var command = new SqlCommand(usesId
            ? "SELECT DoctorId,Slug,FullName,Designation,PrimarySpecialty,Biography,ProfileImagePath,IsActive,IsPublic,Email,Phone,WebsiteUrl,FacebookUrl,LinkedInUrl,ShortIntroduction,YearsOfExperience,AboutImagePath FROM dbo.DoctorProfiles WHERE IsActive=1 AND IsPublic=1 AND DoctorId=@DoctorId"
            : "SELECT DoctorId,Slug,FullName,Designation,PrimarySpecialty,Biography,ProfileImagePath,IsActive,IsPublic,Email,Phone,WebsiteUrl,FacebookUrl,LinkedInUrl,ShortIntroduction,YearsOfExperience,AboutImagePath FROM dbo.DoctorProfiles WHERE IsActive=1 AND IsPublic=1 AND Slug=@Slug", connection);
        if (usesId) command.Parameters.Add("@DoctorId", SqlDbType.Int).Value = parsedId;
        else command.Parameters.Add("@Slug", SqlDbType.NVarChar, 220).Value = slug;
        PublicDoctorProfile? doctor;
        using (var reader = await command.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync() || !MediConnect.API.Services.Doctor.PublicDoctorVisibilityPolicy.CanPublish(reader.GetBoolean(7), reader.GetBoolean(8))) return null;
            doctor = MapPublicDoctor(reader);
        }
        await LoadDetailsAsync(connection, doctor);
        return doctor;
    }

    public async Task<PublicDoctorProfile?> GetSiteProfileAsync()
    {
        using var connection = _factory.GetConnection();
        await connection.OpenAsync();
        // Portfolio home page: main active doctor. IsPublic is used when available; fallback query handles DBs missing that column.
        try
        {
            using var command = new SqlCommand(@"
SELECT TOP (1) DoctorId,Slug,FullName,Designation,PrimarySpecialty,Biography,ProfileImagePath,IsActive,IsPublic,Email,Phone,WebsiteUrl,FacebookUrl,LinkedInUrl,ShortIntroduction,YearsOfExperience,AboutImagePath
FROM dbo.DoctorProfiles
WHERE IsActive = 1
ORDER BY CASE WHEN IsPublic = 1 THEN 0 ELSE 1 END, DoctorId ASC", connection);
            PublicDoctorProfile? doctor;
            using (var reader = await command.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync()) return null;
                doctor = MapPublicDoctor(reader);
            }
            await LoadDetailsAsync(connection, doctor);
            return doctor;
        }
        catch (SqlException ex) when (ex.Number == 207)
        {
            using var command = new SqlCommand(@"
SELECT TOP (1) DoctorId,Slug,FullName,Designation,PrimarySpecialty,Biography,ProfileImagePath,IsActive,CAST(1 AS bit) AS IsPublic,Email,Phone,WebsiteUrl,FacebookUrl,LinkedInUrl,ShortIntroduction,YearsOfExperience,AboutImagePath
FROM dbo.DoctorProfiles
WHERE IsActive = 1
ORDER BY DoctorId ASC", connection);
            PublicDoctorProfile? doctor;
            using (var reader = await command.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync()) return null;
                doctor = MapPublicDoctor(reader);
            }
            await LoadDetailsAsync(connection, doctor);
            return doctor;
        }
    }

    private static PublicDoctorProfile MapPublicDoctor(SqlDataReader reader) => new PublicDoctorProfile
    {
        DoctorId = reader.GetInt32(0),
        Slug = reader.IsDBNull(1) ? null : reader.GetString(1),
        FullName = reader.GetString(2),
        Designation = reader.IsDBNull(3) ? null : reader.GetString(3),
        PrimarySpecialty = reader.IsDBNull(4) ? null : reader.GetString(4),
        Biography = reader.IsDBNull(5) ? null : reader.GetString(5),
        ProfileImagePath = MediConnect.API.Services.Doctor.PublicDoctorVisibilityPolicy.SafeImageReference(reader.IsDBNull(6) ? null : reader.GetString(6)),
        Email = reader.IsDBNull(9) ? null : reader.GetString(9),
        Phone = reader.IsDBNull(10) ? null : reader.GetString(10),
        WebsiteUrl = reader.IsDBNull(11) ? null : reader.GetString(11),
        FacebookUrl = reader.IsDBNull(12) ? null : reader.GetString(12),
        LinkedInUrl = reader.IsDBNull(13) ? null : reader.GetString(13),
        ShortIntroduction = reader.FieldCount > 14 && !reader.IsDBNull(14) ? reader.GetString(14) : null,
        YearsOfExperience = reader.FieldCount > 15 && !reader.IsDBNull(15) ? reader.GetInt32(15) : null,
        AboutImagePath = reader.FieldCount > 16 && !reader.IsDBNull(16) ? reader.GetString(16) : null
    };

    private static async Task LoadDetailsAsync(SqlConnection connection, PublicDoctorProfile doctor)
    {
        using (var cmd = new SqlCommand(@"SELECT Degree FROM dbo.DoctorQualifications WHERE DoctorId=@Id ORDER BY SortOrder,QualificationId;
SELECT SpecializationName FROM dbo.DoctorSpecializations WHERE DoctorId=@Id ORDER BY SpecializationName;
SELECT CONCAT(Organization,CASE WHEN Designation IS NULL THEN N'' ELSE N' - '+Designation END,CASE WHEN StartDate IS NULL THEN N'' ELSE N' ('+CONVERT(NVARCHAR(10),StartDate,23)+N' - '+CASE WHEN IsCurrent=1 THEN N'Present' ELSE COALESCE(CONVERT(NVARCHAR(10),EndDate,23),N'') END+N')' END) FROM dbo.DoctorExperiences WHERE DoctorId=@Id ORDER BY SortOrder,ExperienceId;
SELECT CONCAT(TrainingName,CASE WHEN Institution IS NULL THEN N'' ELSE N' - '+Institution END,CASE WHEN Country IS NULL THEN N'' ELSE N', '+Country END) FROM dbo.DoctorTrainings WHERE DoctorId=@Id ORDER BY TrainingId;
SELECT CONCAT(AwardName,CASE WHEN AwardedBy IS NULL THEN N'' ELSE N' - '+AwardedBy END) FROM dbo.DoctorAwards WHERE DoctorId=@Id ORDER BY AwardDate DESC,AwardId;
SELECT ServiceName FROM dbo.DoctorServices WHERE DoctorId=@Id AND IsActive=1 ORDER BY SortOrder,ServiceId;
SELECT c.ChamberName, c.Address, ds.DayOfWeek, ds.StartTime, ds.EndTime FROM dbo.DoctorSchedules ds INNER JOIN dbo.DoctorChambers c ON c.ChamberId=ds.ChamberId AND c.IsActive=1 WHERE ds.DoctorId=@Id AND ds.IsActive=1 ORDER BY ds.DayOfWeek,ds.StartTime;
SELECT c.ChamberName,c.Address,c.ContactNumber,c.AppointmentFee,c.MapUrl FROM dbo.DoctorChambers c WHERE c.DoctorId=@Id AND c.IsActive=1 ORDER BY c.ChamberName", connection))
        {
            cmd.Parameters.Add("@Id", SqlDbType.Int).Value = doctor.DoctorId;
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) doctor.Qualifications.Add(reader.GetString(0));
            await reader.NextResultAsync(); while (await reader.ReadAsync()) doctor.Specializations.Add(reader.GetString(0));
            await reader.NextResultAsync(); while (await reader.ReadAsync()) doctor.Experiences.Add(reader.GetString(0));
            await reader.NextResultAsync(); while (await reader.ReadAsync()) doctor.Trainings.Add(reader.GetString(0));
            await reader.NextResultAsync(); while (await reader.ReadAsync()) doctor.Awards.Add(reader.GetString(0));
            await reader.NextResultAsync(); while (await reader.ReadAsync()) doctor.Services.Add(reader.GetString(0));
            await reader.NextResultAsync(); while (await reader.ReadAsync()) doctor.Schedules.Add($"{reader.GetString(0)} - {new[] { "", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" }[reader.GetByte(2)]} {reader.GetTimeSpan(3):hh\\:mm}-{reader.GetTimeSpan(4):hh\\:mm}");
            await reader.NextResultAsync(); while (await reader.ReadAsync()) doctor.Chambers.Add(new PublicDoctorChamber { Name = reader.GetString(0), Address = reader.GetString(1), ContactNumber = reader.IsDBNull(2) ? null : reader.GetString(2), AppointmentFee = reader.IsDBNull(3) ? null : reader.GetDecimal(3), MapUrl = reader.IsDBNull(4) ? null : reader.GetString(4) });
        }
        using (var cmd = new SqlCommand(@"SELECT TOP (20) c.ContentId,c.Title,c.Description,c.ContentType,c.PublishedAt FROM dbo.Contents c INNER JOIN dbo.DoctorProfiles d ON d.DoctorId=c.DoctorId WHERE c.DoctorId=@Id AND d.IsActive=1 AND c.IsDeleted=0 AND c.ContentStatus=N'Published' AND c.Visibility=N'Public' ORDER BY c.PublishedAt DESC,c.ContentId DESC", connection))
        {
            cmd.Parameters.Add("@Id", SqlDbType.Int).Value = doctor.DoctorId;
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) doctor.PublicContents.Add(new PublicDoctorContent { ContentId = reader.GetInt64(0), Title = reader.GetString(1), Description = reader.IsDBNull(2) ? null : reader.GetString(2), ContentType = reader.GetString(3), PublishedAt = reader.IsDBNull(4) ? null : reader.GetDateTime(4) });
        }
    }

    private static void AddFilterParameters(SqlCommand c, string? search, string? specialty, int page, int size)
    {
        c.Parameters.Add("@Search", SqlDbType.NVarChar, 500).Value = (object?)search ?? DBNull.Value;
        c.Parameters.Add("@Specialty", SqlDbType.NVarChar, 500).Value = (object?)specialty ?? DBNull.Value;
        c.Parameters.Add("@Offset", SqlDbType.Int).Value = (page - 1) * size;
        c.Parameters.Add("@PageSize", SqlDbType.Int).Value = size;
    }
    private static string EscapeLike(string value) => value.Replace("~", "~~").Replace("%", "~%").Replace("_", "~_").Replace("[", "~[");
}
