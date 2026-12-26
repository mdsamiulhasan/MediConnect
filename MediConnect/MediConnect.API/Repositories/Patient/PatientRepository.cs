using MediConnect.API.Data;
using Microsoft.Data.SqlClient;
using PatientModel = MediConnect.API.Models.Patient.Patient;

namespace MediConnect.API.Repositories.Patient;

public class PatientRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public PatientRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<PatientModel>> GetAllAsync()
    {
        var list = new List<PatientModel>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT PatientId, PatientCode, PatientName, Gender, DateOfBirth, Phone, Email, Address,
       EmergencyContactName, EmergencyContactPhone, CreatedAt, CreatedBy, IsActive, UserId
FROM dbo.Patients
ORDER BY CreatedAt DESC", connection);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(Map(reader));
        }
        return list;
    }

    public async Task<PatientModel?> GetByIdAsync(long patientId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT PatientId, PatientCode, PatientName, Gender, DateOfBirth, Phone, Email, Address,
       EmergencyContactName, EmergencyContactPhone, CreatedAt, CreatedBy, IsActive, UserId
FROM dbo.Patients
WHERE PatientId = @PatientId", connection);
        command.Parameters.AddWithValue("@PatientId", patientId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return Map(reader);
    }

    public async Task<PatientModel?> GetByUserIdAsync(int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT PatientId, PatientCode, PatientName, Gender, DateOfBirth, Phone, Email, Address,
       EmergencyContactName, EmergencyContactPhone, CreatedAt, CreatedBy, IsActive, UserId
FROM dbo.Patients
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
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Patients WHERE UserId = @UserId) THEN 1 ELSE 0 END", connection);
        command.Parameters.AddWithValue("@UserId", userId);
        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task<bool> ExistsByPatientCodeAsync(string patientCode)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Patients WHERE PatientCode = @PatientCode) THEN 1 ELSE 0 END", connection);
        command.Parameters.AddWithValue("@PatientCode", patientCode);
        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task<string> GenerateNextPatientCodeAsync()
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(PatientCode, 3, 20) AS INT)), 0) + 1
FROM dbo.Patients
WHERE PatientCode LIKE 'P-[0-9]%'", connection);
        var next = Convert.ToInt32(await command.ExecuteScalarAsync());
        return $"P-{next:D4}";
    }

    public async Task<long> CreateAsync(PatientModel patient, int? createdBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.Patients
(PatientCode, PatientName, Gender, DateOfBirth, Phone, Email, Address,
 EmergencyContactName, EmergencyContactPhone, CreatedBy, IsActive, UserId)
OUTPUT INSERTED.PatientId
VALUES
(@PatientCode, @PatientName, @Gender, @DateOfBirth, @Phone, @Email, @Address,
 @EmergencyContactName, @EmergencyContactPhone, @CreatedBy, @IsActive, @UserId)", connection);

        command.Parameters.AddWithValue("@PatientCode", patient.PatientCode);
        command.Parameters.AddWithValue("@PatientName", patient.PatientName);
        command.Parameters.AddWithValue("@Gender", (object?)patient.Gender ?? DBNull.Value);
        command.Parameters.AddWithValue("@DateOfBirth", (object?)patient.DateOfBirth ?? DBNull.Value);
        command.Parameters.AddWithValue("@Phone", (object?)patient.Phone ?? DBNull.Value);
        command.Parameters.AddWithValue("@Email", (object?)patient.Email ?? DBNull.Value);
        command.Parameters.AddWithValue("@Address", (object?)patient.Address ?? DBNull.Value);
        command.Parameters.AddWithValue("@EmergencyContactName", (object?)patient.EmergencyContactName ?? DBNull.Value);
        command.Parameters.AddWithValue("@EmergencyContactPhone", (object?)patient.EmergencyContactPhone ?? DBNull.Value);
        command.Parameters.AddWithValue("@CreatedBy", (object?)createdBy ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsActive", patient.IsActive);
        command.Parameters.AddWithValue("@UserId", (object?)patient.UserId ?? DBNull.Value);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt64(result);
    }

    public async Task<bool> UpdateAsync(PatientModel patient)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.Patients
SET PatientName = @PatientName,
    Gender = @Gender,
    DateOfBirth = @DateOfBirth,
    Phone = @Phone,
    Email = @Email,
    Address = @Address,
    EmergencyContactName = @EmergencyContactName,
    EmergencyContactPhone = @EmergencyContactPhone,
    IsActive = @IsActive
WHERE PatientId = @PatientId", connection);

        command.Parameters.AddWithValue("@PatientName", patient.PatientName);
        command.Parameters.AddWithValue("@Gender", (object?)patient.Gender ?? DBNull.Value);
        command.Parameters.AddWithValue("@DateOfBirth", (object?)patient.DateOfBirth ?? DBNull.Value);
        command.Parameters.AddWithValue("@Phone", (object?)patient.Phone ?? DBNull.Value);
        command.Parameters.AddWithValue("@Email", (object?)patient.Email ?? DBNull.Value);
        command.Parameters.AddWithValue("@Address", (object?)patient.Address ?? DBNull.Value);
        command.Parameters.AddWithValue("@EmergencyContactName", (object?)patient.EmergencyContactName ?? DBNull.Value);
        command.Parameters.AddWithValue("@EmergencyContactPhone", (object?)patient.EmergencyContactPhone ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsActive", patient.IsActive);
        command.Parameters.AddWithValue("@PatientId", patient.PatientId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> SetStatusAsync(long patientId, bool isActive)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.Patients
SET IsActive = @IsActive
WHERE PatientId = @PatientId", connection);
        command.Parameters.AddWithValue("@IsActive", isActive);
        command.Parameters.AddWithValue("@PatientId", patientId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    private static PatientModel Map(SqlDataReader reader)
    {
        return new PatientModel
        {
            PatientId = reader.GetInt64(reader.GetOrdinal("PatientId")),
            PatientCode = reader.GetString(reader.GetOrdinal("PatientCode")),
            PatientName = reader.GetString(reader.GetOrdinal("PatientName")),
            Gender = reader.IsDBNull(reader.GetOrdinal("Gender")) ? null : reader.GetString(reader.GetOrdinal("Gender")),
            DateOfBirth = reader.IsDBNull(reader.GetOrdinal("DateOfBirth")) ? null : reader.GetDateTime(reader.GetOrdinal("DateOfBirth")),
            Phone = reader.IsDBNull(reader.GetOrdinal("Phone")) ? null : reader.GetString(reader.GetOrdinal("Phone")),
            Email = reader.IsDBNull(reader.GetOrdinal("Email")) ? null : reader.GetString(reader.GetOrdinal("Email")),
            Address = reader.IsDBNull(reader.GetOrdinal("Address")) ? null : reader.GetString(reader.GetOrdinal("Address")),
            EmergencyContactName = reader.IsDBNull(reader.GetOrdinal("EmergencyContactName")) ? null : reader.GetString(reader.GetOrdinal("EmergencyContactName")),
            EmergencyContactPhone = reader.IsDBNull(reader.GetOrdinal("EmergencyContactPhone")) ? null : reader.GetString(reader.GetOrdinal("EmergencyContactPhone")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
            CreatedBy = reader.IsDBNull(reader.GetOrdinal("CreatedBy")) ? null : reader.GetInt32(reader.GetOrdinal("CreatedBy")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            UserId = reader.IsDBNull(reader.GetOrdinal("UserId")) ? null : reader.GetInt32(reader.GetOrdinal("UserId"))
        };
    }
}
