using MediConnect.API.Data;
using Microsoft.Data.SqlClient;
using AppointmentModel = MediConnect.API.Models.Appointment.Appointment;

namespace MediConnect.API.Repositories.Appointment;

public class AppointmentRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public AppointmentRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<AppointmentModel>> GetAllAsync()
    {
        var list = new List<AppointmentModel>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT AppointmentId, AppointmentNo, DoctorId, PatientId, ChamberId, AppointmentDate, AppointmentTime,
       ProblemDescription, AppointmentStatus, BookingSource, Notes, CreatedAt, CreatedBy, ModifiedAt, ModifiedBy
FROM dbo.Appointments ORDER BY CreatedAt DESC", conn);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    public async Task<List<AppointmentModel>> GetByPatientIdAsync(long patientId)
    {
        var list = new List<AppointmentModel>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT AppointmentId, AppointmentNo, DoctorId, PatientId, ChamberId, AppointmentDate, AppointmentTime,
       ProblemDescription, AppointmentStatus, BookingSource, Notes, CreatedAt, CreatedBy, ModifiedAt, ModifiedBy
FROM dbo.Appointments WHERE PatientId = @PatientId ORDER BY AppointmentDate DESC, AppointmentTime DESC", conn);
        cmd.Parameters.AddWithValue("@PatientId", patientId);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    public async Task<List<AppointmentModel>> GetByDoctorIdAsync(int doctorId)
    {
        var list = new List<AppointmentModel>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT AppointmentId, AppointmentNo, DoctorId, PatientId, ChamberId, AppointmentDate, AppointmentTime,
       ProblemDescription, AppointmentStatus, BookingSource, Notes, CreatedAt, CreatedBy, ModifiedAt, ModifiedBy
FROM dbo.Appointments WHERE DoctorId = @DoctorId ORDER BY AppointmentDate DESC, AppointmentTime DESC", conn);
        cmd.Parameters.AddWithValue("@DoctorId", doctorId);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    public async Task<AppointmentModel?> GetByIdAsync(long appointmentId)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT AppointmentId, AppointmentNo, DoctorId, PatientId, ChamberId, AppointmentDate, AppointmentTime,
       ProblemDescription, AppointmentStatus, BookingSource, Notes, CreatedAt, CreatedBy, ModifiedAt, ModifiedBy
FROM dbo.Appointments WHERE AppointmentId = @AppointmentId", conn);
        cmd.Parameters.AddWithValue("@AppointmentId", appointmentId);
        using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return Map(reader);
    }

    public async Task<bool> UpdateAsync(AppointmentModel appt, int? modifiedBy)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
UPDATE dbo.Appointments
SET DoctorId = @DoctorId,
    ChamberId = @ChamberId,
    AppointmentDate = @AppointmentDate,
    AppointmentTime = @AppointmentTime,
    ProblemDescription = @ProblemDescription,
    Notes = @Notes,
    ModifiedAt = SYSUTCDATETIME(),
    ModifiedBy = @ModifiedBy
WHERE AppointmentId = @AppointmentId", conn);
        cmd.Parameters.AddWithValue("@DoctorId", appt.DoctorId);
        cmd.Parameters.AddWithValue("@ChamberId", appt.ChamberId);
        cmd.Parameters.AddWithValue("@AppointmentDate", appt.AppointmentDate.Date);
        cmd.Parameters.AddWithValue("@AppointmentTime", appt.AppointmentTime);
        cmd.Parameters.AddWithValue("@ProblemDescription", (object?)appt.ProblemDescription ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Notes", (object?)appt.Notes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ModifiedBy", (object?)modifiedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AppointmentId", appt.AppointmentId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> HasConflictAsync(int doctorId, int chamberId, DateTime date, TimeSpan time)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT CASE WHEN EXISTS (
  SELECT 1 FROM dbo.Appointments
  WHERE DoctorId = @DoctorId AND ChamberId = @ChamberId AND AppointmentDate = @AppointmentDate AND AppointmentTime = @AppointmentTime
    AND AppointmentStatus IN ('Pending','Confirmed')
) THEN 1 ELSE 0 END", conn);
        cmd.Parameters.AddWithValue("@DoctorId", doctorId);
        cmd.Parameters.AddWithValue("@ChamberId", chamberId);
        cmd.Parameters.AddWithValue("@AppointmentDate", date.Date);
        cmd.Parameters.AddWithValue("@AppointmentTime", time);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 1;
    }

    public async Task<long> CreateAsync(AppointmentModel appt, int? createdBy)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        var apptNo = "APT-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
        using var cmd = new SqlCommand(@"
INSERT INTO dbo.Appointments
(AppointmentNo, DoctorId, PatientId, ChamberId, AppointmentDate, AppointmentTime, ProblemDescription,
 AppointmentStatus, BookingSource, Notes, CreatedBy)
OUTPUT INSERTED.AppointmentId
VALUES
(@AppointmentNo, @DoctorId, @PatientId, @ChamberId, @AppointmentDate, @AppointmentTime, @ProblemDescription,
 'Pending', 'Website', @Notes, @CreatedBy)", conn);
        cmd.Parameters.AddWithValue("@AppointmentNo", apptNo);
        cmd.Parameters.AddWithValue("@DoctorId", appt.DoctorId);
        cmd.Parameters.AddWithValue("@PatientId", appt.PatientId);
        cmd.Parameters.AddWithValue("@ChamberId", appt.ChamberId);
        cmd.Parameters.AddWithValue("@AppointmentDate", appt.AppointmentDate.Date);
        cmd.Parameters.AddWithValue("@AppointmentTime", appt.AppointmentTime);
        cmd.Parameters.AddWithValue("@ProblemDescription", (object?)appt.ProblemDescription ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Notes", (object?)appt.Notes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedBy", (object?)createdBy ?? DBNull.Value);
        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt64(result);
    }

    public async Task<bool> UpdateStatusAsync(long appointmentId, string status, int? modifiedBy, string? notes)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
UPDATE dbo.Appointments
SET AppointmentStatus = @Status,
    Notes = COALESCE(@Notes, Notes),
    ModifiedAt = SYSUTCDATETIME(),
    ModifiedBy = @ModifiedBy
WHERE AppointmentId = @AppointmentId", conn);
        cmd.Parameters.AddWithValue("@Status", status);
        cmd.Parameters.AddWithValue("@Notes", (object?)notes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ModifiedBy", (object?)modifiedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AppointmentId", appointmentId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<List<(int DoctorId, string FullName)>> GetActiveDoctorsAsync()
    {
        var list = new List<(int, string)>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"SELECT DoctorId, FullName FROM dbo.DoctorProfiles WHERE IsActive = 1 ORDER BY FullName", conn);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add((reader.GetInt32(0), reader.GetString(1)));
        }
        return list;
    }

    public async Task<List<(int ChamberId, string ChamberName, int DoctorId)>> GetDoctorChambersAsync(int doctorId)
    {
        var list = new List<(int, string, int)>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"SELECT ChamberId, ChamberName, DoctorId FROM dbo.DoctorChambers WHERE DoctorId = @DoctorId AND IsActive = 1 ORDER BY ChamberName", conn);
        cmd.Parameters.AddWithValue("@DoctorId", doctorId);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add((reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2)));
        }
        return list;
    }

    public async Task<List<(int ScheduleId, int DoctorId, int ChamberId, byte DayOfWeek, TimeSpan StartTime, TimeSpan EndTime, int? MaxPatients)>> GetDoctorSchedulesAsync(int doctorId)
    {
        var list = new List<(int, int, int, byte, TimeSpan, TimeSpan, int?)>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"SELECT ScheduleId, DoctorId, ChamberId, DayOfWeek, StartTime, EndTime, MaxPatients FROM dbo.DoctorSchedules WHERE DoctorId = @DoctorId AND IsActive = 1 ORDER BY DayOfWeek, StartTime", conn);
        cmd.Parameters.AddWithValue("@DoctorId", doctorId);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var maxP = reader.IsDBNull(6) ? (int?)null : reader.GetInt32(6);
            list.Add((reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetByte(3), (TimeSpan)reader.GetValue(4), (TimeSpan)reader.GetValue(5), maxP));
        }
        return list;
    }

    private static AppointmentModel Map(SqlDataReader r)
    {
        return new AppointmentModel
        {
            AppointmentId = r.GetInt64(r.GetOrdinal("AppointmentId")),
            AppointmentNo = r.GetString(r.GetOrdinal("AppointmentNo")),
            DoctorId = r.GetInt32(r.GetOrdinal("DoctorId")),
            PatientId = r.GetInt64(r.GetOrdinal("PatientId")),
            ChamberId = r.GetInt32(r.GetOrdinal("ChamberId")),
            AppointmentDate = r.GetDateTime(r.GetOrdinal("AppointmentDate")),
            AppointmentTime = (TimeSpan)r.GetValue(r.GetOrdinal("AppointmentTime")),
            ProblemDescription = r.IsDBNull(r.GetOrdinal("ProblemDescription")) ? null : r.GetString(r.GetOrdinal("ProblemDescription")),
            AppointmentStatus = r.GetString(r.GetOrdinal("AppointmentStatus")),
            BookingSource = r.GetString(r.GetOrdinal("BookingSource")),
            Notes = r.IsDBNull(r.GetOrdinal("Notes")) ? null : r.GetString(r.GetOrdinal("Notes")),
            CreatedAt = r.GetDateTime(r.GetOrdinal("CreatedAt")),
            CreatedBy = r.IsDBNull(r.GetOrdinal("CreatedBy")) ? null : r.GetInt32(r.GetOrdinal("CreatedBy")),
            ModifiedAt = r.IsDBNull(r.GetOrdinal("ModifiedAt")) ? null : r.GetDateTime(r.GetOrdinal("ModifiedAt")),
            ModifiedBy = r.IsDBNull(r.GetOrdinal("ModifiedBy")) ? null : r.GetInt32(r.GetOrdinal("ModifiedBy"))
        };
    }
}
