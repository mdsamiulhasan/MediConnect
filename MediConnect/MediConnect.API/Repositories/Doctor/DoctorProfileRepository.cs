using MediConnect.API.Data;
using MediConnect.API.Models.Doctor;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Doctor;

public class DoctorProfileRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public DoctorProfileRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    private const string SelectColumns = @"
DoctorId, UserId, FullName, Slug, Designation, PrimarySpecialty, Biography,
       ProfileImagePath, SignatureImagePath, Email, Phone, WebsiteUrl, FacebookUrl, LinkedInUrl,
       IsActive, IsPublic, ShortIntroduction, YearsOfExperience, AboutImagePath,
       CreatedAt, CreatedBy, ModifiedAt, ModifiedBy";

    public async Task<List<DoctorProfile>> GetAllAsync()
    {
        var list = new List<DoctorProfile>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand($@"
SELECT {SelectColumns}
FROM dbo.DoctorProfiles
ORDER BY FullName", connection);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(Map(reader));
        }

        return list;
    }

    public async Task<DoctorProfile?> GetByIdAsync(int doctorId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand($@"
SELECT {SelectColumns}
FROM dbo.DoctorProfiles
WHERE DoctorId = @DoctorId", connection);

        command.Parameters.AddWithValue("@DoctorId", doctorId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return Map(reader);
    }

    public async Task<DoctorProfile?> GetByUserIdAsync(int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand($@"
SELECT {SelectColumns}
FROM dbo.DoctorProfiles
WHERE UserId = @UserId", connection);

        command.Parameters.AddWithValue("@UserId", userId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return Map(reader);
    }

    public async Task<bool> ExistsByUserIdAsync(int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.DoctorProfiles WHERE UserId = @UserId) THEN 1 ELSE 0 END", connection);
        command.Parameters.AddWithValue("@UserId", userId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task<int> CreateAsync(DoctorProfile profile, int? createdBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.DoctorProfiles
(UserId, FullName, Slug, Designation, PrimarySpecialty, Biography, ProfileImagePath, SignatureImagePath,
 Email, Phone, WebsiteUrl, FacebookUrl, LinkedInUrl, IsActive, IsPublic, ShortIntroduction, YearsOfExperience, AboutImagePath, CreatedBy)
OUTPUT INSERTED.DoctorId
VALUES
(@UserId, @FullName, @Slug, @Designation, @PrimarySpecialty, @Biography, @ProfileImagePath, @SignatureImagePath,
 @Email, @Phone, @WebsiteUrl, @FacebookUrl, @LinkedInUrl, @IsActive, @IsPublic, @ShortIntroduction, @YearsOfExperience, @AboutImagePath, @CreatedBy)", connection);

        command.Parameters.AddWithValue("@UserId", (object?)profile.UserId ?? DBNull.Value);
        command.Parameters.AddWithValue("@FullName", profile.FullName);
        command.Parameters.AddWithValue("@Slug", (object?)profile.Slug ?? DBNull.Value);
        command.Parameters.AddWithValue("@Designation", (object?)profile.Designation ?? DBNull.Value);
        command.Parameters.AddWithValue("@PrimarySpecialty", (object?)profile.PrimarySpecialty ?? DBNull.Value);
        command.Parameters.AddWithValue("@Biography", (object?)profile.Biography ?? DBNull.Value);
        command.Parameters.AddWithValue("@ProfileImagePath", (object?)profile.ProfileImagePath ?? DBNull.Value);
        command.Parameters.AddWithValue("@SignatureImagePath", (object?)profile.SignatureImagePath ?? DBNull.Value);
        command.Parameters.AddWithValue("@Email", (object?)profile.Email ?? DBNull.Value);
        command.Parameters.AddWithValue("@Phone", (object?)profile.Phone ?? DBNull.Value);
        command.Parameters.AddWithValue("@WebsiteUrl", (object?)profile.WebsiteUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@FacebookUrl", (object?)profile.FacebookUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@LinkedInUrl", (object?)profile.LinkedInUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsActive", profile.IsActive);
        command.Parameters.AddWithValue("@IsPublic", profile.IsPublic);
        command.Parameters.AddWithValue("@ShortIntroduction", (object?)profile.ShortIntroduction ?? DBNull.Value);
        command.Parameters.AddWithValue("@YearsOfExperience", (object?)profile.YearsOfExperience ?? DBNull.Value);
        command.Parameters.AddWithValue("@AboutImagePath", (object?)profile.AboutImagePath ?? DBNull.Value);
        command.Parameters.AddWithValue("@CreatedBy", (object?)createdBy ?? DBNull.Value);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<bool> UpdateAsync(DoctorProfile profile, int? modifiedBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.DoctorProfiles
SET FullName = @FullName,
    Slug = @Slug,
    Designation = @Designation,
    PrimarySpecialty = @PrimarySpecialty,
    Biography = @Biography,
    ProfileImagePath = @ProfileImagePath,
    SignatureImagePath = @SignatureImagePath,
    Email = @Email,
    Phone = @Phone,
    WebsiteUrl = @WebsiteUrl,
    FacebookUrl = @FacebookUrl,
    LinkedInUrl = @LinkedInUrl,
    IsActive = @IsActive,
    IsPublic = @IsPublic,
    ShortIntroduction = @ShortIntroduction,
    YearsOfExperience = @YearsOfExperience,
    AboutImagePath = @AboutImagePath,
    ModifiedAt = SYSUTCDATETIME(),
    ModifiedBy = @ModifiedBy
WHERE DoctorId = @DoctorId", connection);

        command.Parameters.AddWithValue("@FullName", profile.FullName);
        command.Parameters.AddWithValue("@Slug", (object?)profile.Slug ?? DBNull.Value);
        command.Parameters.AddWithValue("@Designation", (object?)profile.Designation ?? DBNull.Value);
        command.Parameters.AddWithValue("@PrimarySpecialty", (object?)profile.PrimarySpecialty ?? DBNull.Value);
        command.Parameters.AddWithValue("@Biography", (object?)profile.Biography ?? DBNull.Value);
        command.Parameters.AddWithValue("@ProfileImagePath", (object?)profile.ProfileImagePath ?? DBNull.Value);
        command.Parameters.AddWithValue("@SignatureImagePath", (object?)profile.SignatureImagePath ?? DBNull.Value);
        command.Parameters.AddWithValue("@Email", (object?)profile.Email ?? DBNull.Value);
        command.Parameters.AddWithValue("@Phone", (object?)profile.Phone ?? DBNull.Value);
        command.Parameters.AddWithValue("@WebsiteUrl", (object?)profile.WebsiteUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@FacebookUrl", (object?)profile.FacebookUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@LinkedInUrl", (object?)profile.LinkedInUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsActive", profile.IsActive);
        command.Parameters.AddWithValue("@IsPublic", profile.IsPublic);
        command.Parameters.AddWithValue("@ShortIntroduction", (object?)profile.ShortIntroduction ?? DBNull.Value);
        command.Parameters.AddWithValue("@YearsOfExperience", (object?)profile.YearsOfExperience ?? DBNull.Value);
        command.Parameters.AddWithValue("@AboutImagePath", (object?)profile.AboutImagePath ?? DBNull.Value);
        command.Parameters.AddWithValue("@ModifiedBy", (object?)modifiedBy ?? DBNull.Value);
        command.Parameters.AddWithValue("@DoctorId", profile.DoctorId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> SetStatusAsync(int doctorId, bool isActive, int? modifiedBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.DoctorProfiles
SET IsActive = @IsActive,
    ModifiedAt = SYSUTCDATETIME(),
    ModifiedBy = @ModifiedBy
WHERE DoctorId = @DoctorId", connection);

        command.Parameters.AddWithValue("@IsActive", isActive);
        command.Parameters.AddWithValue("@ModifiedBy", (object?)modifiedBy ?? DBNull.Value);
        command.Parameters.AddWithValue("@DoctorId", doctorId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> SetPublicVisibilityAsync(int doctorId, bool isPublic)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"UPDATE dbo.DoctorProfiles SET IsPublic=@IsPublic
WHERE DoctorId=@DoctorId AND (@IsPublic=0 OR IsActive=1)", connection);
        command.Parameters.Add("@IsPublic", System.Data.SqlDbType.Bit).Value = isPublic;
        command.Parameters.Add("@DoctorId", System.Data.SqlDbType.Int).Value = doctorId;
        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(int doctorId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"DELETE FROM dbo.DoctorProfiles WHERE DoctorId=@DoctorId", connection);
        command.Parameters.AddWithValue("@DoctorId", doctorId);
        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> SlugExistsAsync(string slug, int? excludeDoctorId = null)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT TOP 1 1
FROM dbo.DoctorProfiles
WHERE Slug = @Slug AND (@ExcludeDoctorId IS NULL OR DoctorId <> @ExcludeDoctorId)", connection);
        command.Parameters.AddWithValue("@Slug", slug);
        command.Parameters.AddWithValue("@ExcludeDoctorId", (object?)excludeDoctorId ?? DBNull.Value);
        var result = await command.ExecuteScalarAsync();
        return result != null && result != DBNull.Value;
    }

    public async Task<bool> NameExistsAsync(string fullName, int? excludeDoctorId = null)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT TOP 1 1
FROM dbo.DoctorProfiles
WHERE LTRIM(RTRIM(FullName)) = LTRIM(RTRIM(@FullName))
  AND (@ExcludeDoctorId IS NULL OR DoctorId <> @ExcludeDoctorId)", connection);
        command.Parameters.AddWithValue("@FullName", fullName);
        command.Parameters.AddWithValue("@ExcludeDoctorId", (object?)excludeDoctorId ?? DBNull.Value);
        var result = await command.ExecuteScalarAsync();
        return result != null && result != DBNull.Value;
    }

    private static DoctorProfile Map(SqlDataReader reader)
    {
        return new DoctorProfile
        {
            DoctorId = reader.GetInt32(reader.GetOrdinal("DoctorId")),
            UserId = reader.IsDBNull(reader.GetOrdinal("UserId")) ? null : reader.GetInt32(reader.GetOrdinal("UserId")),
            FullName = reader.GetString(reader.GetOrdinal("FullName")),
            Slug = reader.IsDBNull(reader.GetOrdinal("Slug")) ? null : reader.GetString(reader.GetOrdinal("Slug")),
            Designation = reader.IsDBNull(reader.GetOrdinal("Designation")) ? null : reader.GetString(reader.GetOrdinal("Designation")),
            PrimarySpecialty = reader.IsDBNull(reader.GetOrdinal("PrimarySpecialty")) ? null : reader.GetString(reader.GetOrdinal("PrimarySpecialty")),
            Biography = reader.IsDBNull(reader.GetOrdinal("Biography")) ? null : reader.GetString(reader.GetOrdinal("Biography")),
            ProfileImagePath = reader.IsDBNull(reader.GetOrdinal("ProfileImagePath")) ? null : reader.GetString(reader.GetOrdinal("ProfileImagePath")),
            SignatureImagePath = reader.IsDBNull(reader.GetOrdinal("SignatureImagePath")) ? null : reader.GetString(reader.GetOrdinal("SignatureImagePath")),
            Email = reader.IsDBNull(reader.GetOrdinal("Email")) ? null : reader.GetString(reader.GetOrdinal("Email")),
            Phone = reader.IsDBNull(reader.GetOrdinal("Phone")) ? null : reader.GetString(reader.GetOrdinal("Phone")),
            WebsiteUrl = reader.IsDBNull(reader.GetOrdinal("WebsiteUrl")) ? null : reader.GetString(reader.GetOrdinal("WebsiteUrl")),
            FacebookUrl = reader.IsDBNull(reader.GetOrdinal("FacebookUrl")) ? null : reader.GetString(reader.GetOrdinal("FacebookUrl")),
            LinkedInUrl = reader.IsDBNull(reader.GetOrdinal("LinkedInUrl")) ? null : reader.GetString(reader.GetOrdinal("LinkedInUrl")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            IsPublic = HasColumn(reader, "IsPublic") && !reader.IsDBNull(reader.GetOrdinal("IsPublic")) ? reader.GetBoolean(reader.GetOrdinal("IsPublic")) : true,
            ShortIntroduction = HasColumn(reader, "ShortIntroduction") && !reader.IsDBNull(reader.GetOrdinal("ShortIntroduction")) ? reader.GetString(reader.GetOrdinal("ShortIntroduction")) : null,
            YearsOfExperience = HasColumn(reader, "YearsOfExperience") && !reader.IsDBNull(reader.GetOrdinal("YearsOfExperience")) ? reader.GetInt32(reader.GetOrdinal("YearsOfExperience")) : null,
            AboutImagePath = HasColumn(reader, "AboutImagePath") && !reader.IsDBNull(reader.GetOrdinal("AboutImagePath")) ? reader.GetString(reader.GetOrdinal("AboutImagePath")) : null,
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
            CreatedBy = reader.IsDBNull(reader.GetOrdinal("CreatedBy")) ? null : reader.GetInt32(reader.GetOrdinal("CreatedBy")),
            ModifiedAt = reader.IsDBNull(reader.GetOrdinal("ModifiedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("ModifiedAt")),
            ModifiedBy = reader.IsDBNull(reader.GetOrdinal("ModifiedBy")) ? null : reader.GetInt32(reader.GetOrdinal("ModifiedBy"))
        };
    }

    private static bool HasColumn(SqlDataReader reader, string columnName)
    {
        for (var i = 0; i < reader.FieldCount; i++)
        {
            if (reader.GetName(i).Equals(columnName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
