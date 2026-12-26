using MediConnect.API.Data;
using Microsoft.Data.SqlClient;
using AppointmentRequestModel = MediConnect.API.Models.Appointment.AppointmentRequest;

namespace MediConnect.API.Repositories.Appointment;

public class AppointmentRequestRepository
{
    private readonly DbConnectionFactory _factory;
    public AppointmentRequestRepository(DbConnectionFactory factory) { _factory = factory; }

    public async Task<long> CreateAsync(AppointmentRequestModel r)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
INSERT INTO dbo.AppointmentRequests
(DoctorId, ChamberId, PatientName, PhoneNumber, EmailAddress, AppointmentDate, PreferredTime, Problem, Status, AdminNotes, CreatedAt)
OUTPUT INSERTED.AppointmentRequestId
VALUES (@DoctorId,@ChamberId,@PatientName,@PhoneNumber,@EmailAddress,@AppointmentDate,@PreferredTime,@Problem,'Pending',NULL,SYSUTCDATETIME())", conn);
        cmd.Parameters.AddWithValue("@DoctorId", (object?)r.DoctorId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ChamberId", (object?)r.ChamberId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@PatientName", r.PatientName);
        cmd.Parameters.AddWithValue("@PhoneNumber", r.PhoneNumber);
        cmd.Parameters.AddWithValue("@EmailAddress", (object?)r.EmailAddress ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AppointmentDate", (object?)r.AppointmentDate ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@PreferredTime", (object?)r.PreferredTime ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Problem", (object?)r.Problem ?? DBNull.Value);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    public async Task<List<AppointmentRequestModel>> GetAllAsync(string? status = null, string? search = null, DateTime? fromDate = null, DateTime? toDate = null)
    {
        var list = new List<AppointmentRequestModel>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        var sql = @"
SELECT ar.AppointmentRequestId, ar.DoctorId, ar.ChamberId, ar.PatientName, ar.PhoneNumber, ar.EmailAddress,
       ar.AppointmentDate, ar.PreferredTime, ar.Problem, ar.Status, ar.AdminNotes, ar.AppointmentId, ar.CreatedAt, ar.UpdatedAt,
       d.FullName AS DoctorName, c.ChamberName
FROM dbo.AppointmentRequests ar
LEFT JOIN dbo.DoctorProfiles d ON d.DoctorId = ar.DoctorId
LEFT JOIN dbo.DoctorChambers c ON c.ChamberId = ar.ChamberId
WHERE ((@Status IS NULL AND ar.Status <> 'Confirmed') OR (@Status IS NOT NULL AND ar.Status = @Status))
  AND (@Search IS NULL OR ar.PatientName LIKE @Search OR ar.PhoneNumber LIKE @Search OR ar.EmailAddress LIKE @Search OR ar.Status LIKE @Search)
  AND (@FromDate IS NULL OR ar.AppointmentDate >= @FromDate)
  AND (@ToDate IS NULL OR ar.AppointmentDate < @ToDate)
ORDER BY ar.CreatedAt DESC, ar.AppointmentRequestId DESC";
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Status", string.IsNullOrWhiteSpace(status) ? DBNull.Value : status.Trim());
        cmd.Parameters.AddWithValue("@Search", string.IsNullOrWhiteSpace(search) ? DBNull.Value : $"%{search.Trim()}%");
        cmd.Parameters.Add("@FromDate", System.Data.SqlDbType.Date).Value = (object?)fromDate?.Date ?? DBNull.Value;
        cmd.Parameters.Add("@ToDate", System.Data.SqlDbType.Date).Value = (object?)toDate?.Date.AddDays(1) ?? DBNull.Value;
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    public async Task<AppointmentRequestModel?> GetByIdAsync(long id)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT ar.AppointmentRequestId, ar.DoctorId, ar.ChamberId, ar.PatientName, ar.PhoneNumber, ar.EmailAddress,
       ar.AppointmentDate, ar.PreferredTime, ar.Problem, ar.Status, ar.AdminNotes, ar.AppointmentId, ar.CreatedAt, ar.UpdatedAt,
       d.FullName AS DoctorName, c.ChamberName
FROM dbo.AppointmentRequests ar
LEFT JOIN dbo.DoctorProfiles d ON d.DoctorId = ar.DoctorId
LEFT JOIN dbo.DoctorChambers c ON c.ChamberId = ar.ChamberId
WHERE ar.AppointmentRequestId = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<AppointmentRequestModel?> GetByAppointmentIdAsync(long appointmentId)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT TOP 1 ar.AppointmentRequestId, ar.DoctorId, ar.ChamberId, ar.PatientName, ar.PhoneNumber, ar.EmailAddress,
       ar.AppointmentDate, ar.PreferredTime, ar.Problem, ar.Status, ar.AdminNotes, ar.AppointmentId, ar.CreatedAt, ar.UpdatedAt,
       d.FullName AS DoctorName, c.ChamberName
FROM dbo.AppointmentRequests ar
LEFT JOIN dbo.DoctorProfiles d ON d.DoctorId = ar.DoctorId
LEFT JOIN dbo.DoctorChambers c ON c.ChamberId = ar.ChamberId
WHERE ar.AppointmentId = @AppointmentId
ORDER BY ar.AppointmentRequestId DESC", conn);
        cmd.Parameters.AddWithValue("@AppointmentId", appointmentId);
        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<bool> UpdateStatusAsync(long id, string status, string? adminNotes, long? appointmentId = null)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
UPDATE dbo.AppointmentRequests
SET Status = @Status,
    AdminNotes = @AdminNotes,
    AppointmentId = @AppointmentId,
    UpdatedAt = SYSUTCDATETIME()
WHERE AppointmentRequestId = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.Parameters.AddWithValue("@Status", status);
        cmd.Parameters.AddWithValue("@AdminNotes", (object?)adminNotes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AppointmentId", (object?)appointmentId ?? DBNull.Value);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static AppointmentRequestModel Map(SqlDataReader r) => new()
    {
        AppointmentRequestId = r.GetInt64(r.GetOrdinal("AppointmentRequestId")),
        DoctorId = r.IsDBNull(r.GetOrdinal("DoctorId")) ? null : r.GetInt32(r.GetOrdinal("DoctorId")),
        ChamberId = r.IsDBNull(r.GetOrdinal("ChamberId")) ? null : r.GetInt32(r.GetOrdinal("ChamberId")),
        PatientName = r.GetString(r.GetOrdinal("PatientName")),
        PhoneNumber = r.GetString(r.GetOrdinal("PhoneNumber")),
        EmailAddress = r.IsDBNull(r.GetOrdinal("EmailAddress")) ? null : r.GetString(r.GetOrdinal("EmailAddress")),
        AppointmentDate = r.IsDBNull(r.GetOrdinal("AppointmentDate")) ? null : r.GetDateTime(r.GetOrdinal("AppointmentDate")),
        PreferredTime = r.IsDBNull(r.GetOrdinal("PreferredTime")) ? null : r.GetString(r.GetOrdinal("PreferredTime")),
        Problem = r.IsDBNull(r.GetOrdinal("Problem")) ? null : r.GetString(r.GetOrdinal("Problem")),
        Status = r.GetString(r.GetOrdinal("Status")),
        AdminNotes = r.IsDBNull(r.GetOrdinal("AdminNotes")) ? null : r.GetString(r.GetOrdinal("AdminNotes")),
        AppointmentId = r.IsDBNull(r.GetOrdinal("AppointmentId")) ? null : r.GetInt64(r.GetOrdinal("AppointmentId")),
        CreatedAt = r.GetDateTime(r.GetOrdinal("CreatedAt")),
        UpdatedAt = r.IsDBNull(r.GetOrdinal("UpdatedAt")) ? null : r.GetDateTime(r.GetOrdinal("UpdatedAt")),
        DoctorName = r.IsDBNull(r.GetOrdinal("DoctorName")) ? null : r.GetString(r.GetOrdinal("DoctorName")),
        ChamberName = r.IsDBNull(r.GetOrdinal("ChamberName")) ? null : r.GetString(r.GetOrdinal("ChamberName"))
    };
}
