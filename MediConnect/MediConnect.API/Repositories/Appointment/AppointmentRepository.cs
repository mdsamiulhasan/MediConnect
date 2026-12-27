using System.Data;
using MediConnect.API.Data;
using MediConnect.API.ViewModels.Appointment;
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

    private const string AppointmentSelect = @"
SELECT a.AppointmentId, a.AppointmentNo, a.DoctorId, a.PatientId, a.ChamberId, a.AppointmentDate, a.AppointmentTime,
       a.ProblemDescription, a.AppointmentStatus, a.BookingSource, a.Notes, a.CreatedAt, a.CreatedBy, a.ModifiedAt, a.ModifiedBy,
       d.FullName AS DoctorName,
       p.PatientName,
       p.Phone AS PatientPhone,
       c.ChamberName
FROM dbo.Appointments a
LEFT JOIN dbo.DoctorProfiles d ON d.DoctorId = a.DoctorId
LEFT JOIN dbo.Patients p ON p.PatientId = a.PatientId
LEFT JOIN dbo.DoctorChambers c ON c.ChamberId = a.ChamberId";

    public async Task<List<AppointmentModel>> GetAllAsync(string? status = null)
    {
        var list = new List<AppointmentModel>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(AppointmentSelect + @"
WHERE (@Status IS NULL OR a.AppointmentStatus = @Status)
ORDER BY a.CreatedAt DESC, a.AppointmentId DESC", conn);
        cmd.Parameters.AddWithValue("@Status", string.IsNullOrWhiteSpace(status) ? DBNull.Value : status.Trim());
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    /// <summary>
    /// Returns appointments filtered, searched, sorted and optionally paged in SQL Server.
    /// PageSize &lt;= 0 returns all matching rows (used by export/print).
    /// </summary>
    public async Task<(List<AppointmentModel> Items, int TotalCount, int Page, int PageSize)> GetFilteredAsync(AppointmentFilterVM filter)
    {
        var list = new List<AppointmentModel>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();

        const string where = @"
WHERE (@Status IS NULL OR a.AppointmentStatus = @Status)
  AND (@PatientId IS NULL OR a.PatientId = @PatientId)
  AND (@DoctorId IS NULL OR a.DoctorId = @DoctorId)
  AND (@FromDate IS NULL OR a.AppointmentDate >= @FromDate)
  AND (@ToDateExclusive IS NULL OR a.AppointmentDate < @ToDateExclusive)
  AND (
        @Search IS NULL
        OR a.AppointmentNo LIKE @Search ESCAPE '\'
        OR ISNULL(d.FullName, N'') LIKE @Search ESCAPE '\'
        OR ISNULL(p.PatientName, N'') LIKE @Search ESCAPE '\'
        OR ISNULL(p.Phone, N'') LIKE @Search ESCAPE '\'
        OR ISNULL(c.ChamberName, N'') LIKE @Search ESCAPE '\'
        OR a.AppointmentStatus LIKE @Search ESCAPE '\'
        OR ISNULL(a.BookingSource, N'') LIKE @Search ESCAPE '\'
        OR ISNULL(a.ProblemDescription, N'') LIKE @Search ESCAPE '\'
        OR ISNULL(a.Notes, N'') LIKE @Search ESCAPE '\'
      )";

        var page = Math.Max(1, filter.Page);
        var pageSize = filter.PageSize > 0 ? Math.Min(filter.PageSize, 200) : 0;
        var total = 0;

        if (pageSize > 0)
        {
            using var countCmd = new SqlCommand($@"
SELECT COUNT(1)
FROM dbo.Appointments a
LEFT JOIN dbo.DoctorProfiles d ON d.DoctorId = a.DoctorId
LEFT JOIN dbo.Patients p ON p.PatientId = a.PatientId
LEFT JOIN dbo.DoctorChambers c ON c.ChamberId = a.ChamberId
{where}", conn);
            AddFilterParameters(countCmd, filter);
            total = Convert.ToInt32(await countCmd.ExecuteScalarAsync());

            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            if (page > totalPages) page = totalPages;
        }

        var orderBy = BuildOrderBy(filter.SortBy, filter.SortDir);
        var sql = AppointmentSelect + "\n" + where + "\nORDER BY " + orderBy;
        if (pageSize > 0)
        {
            sql += "\nOFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";
        }

        using (var cmd = new SqlCommand(sql, conn))
        {
            AddFilterParameters(cmd, filter);
            if (pageSize > 0)
            {
                cmd.Parameters.Add("@Offset", SqlDbType.Int).Value = (page - 1) * pageSize;
                cmd.Parameters.Add("@PageSize", SqlDbType.Int).Value = pageSize;
            }

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) list.Add(Map(reader));
        }

        if (pageSize == 0)
        {
            page = 1;
            total = list.Count;
        }

        return (list, total, page, pageSize);
    }

    private static void AddFilterParameters(SqlCommand cmd, AppointmentFilterVM filter)
    {
        cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 60).Value =
            string.IsNullOrWhiteSpace(filter.Status) ? DBNull.Value : filter.Status.Trim();
        cmd.Parameters.Add("@PatientId", SqlDbType.BigInt).Value = (object?)filter.PatientId ?? DBNull.Value;
        cmd.Parameters.Add("@DoctorId", SqlDbType.Int).Value = (object?)filter.DoctorId ?? DBNull.Value;
        cmd.Parameters.Add("@FromDate", SqlDbType.Date).Value = (object?)filter.FromDate?.Date ?? DBNull.Value;
        cmd.Parameters.Add("@ToDateExclusive", SqlDbType.Date).Value = (object?)filter.ToDateExclusive?.Date ?? DBNull.Value;

        var searchPattern = string.IsNullOrWhiteSpace(filter.Search)
            ? null
            : "%" + EscapeLike(filter.Search.Trim()) + "%";
        cmd.Parameters.Add("@Search", SqlDbType.NVarChar, 500).Value = (object?)searchPattern ?? DBNull.Value;
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\")
             .Replace("%", "\\%")
             .Replace("_", "\\_")
             .Replace("[", "\\[");

    private static string BuildOrderBy(string? sortBy, string? sortDir)
    {
        var dir = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
        var key = (sortBy ?? "date").Trim().ToLowerInvariant();

        return key switch
        {
            "appointmentno" or "no" =>
                $"a.AppointmentNo {dir}, a.AppointmentDate DESC, a.AppointmentTime DESC, a.AppointmentId DESC",
            "time" =>
                $"a.AppointmentTime {dir}, a.AppointmentDate {dir}, a.AppointmentId {dir}",
            "doctor" =>
                $"COALESCE(d.FullName, N'') {dir}, a.AppointmentDate DESC, a.AppointmentTime DESC, a.AppointmentId DESC",
            "patient" =>
                $"COALESCE(p.PatientName, N'') {dir}, a.AppointmentDate DESC, a.AppointmentTime DESC, a.AppointmentId DESC",
            "phone" =>
                $"COALESCE(p.Phone, N'') {dir}, a.AppointmentDate DESC, a.AppointmentTime DESC, a.AppointmentId DESC",
            "chamber" =>
                $"COALESCE(c.ChamberName, N'') {dir}, a.AppointmentDate DESC, a.AppointmentTime DESC, a.AppointmentId DESC",
            "status" =>
                $"a.AppointmentStatus {dir}, a.AppointmentDate DESC, a.AppointmentTime DESC, a.AppointmentId DESC",
            "createdat" or "created" =>
                $"a.CreatedAt {dir}, a.AppointmentId {dir}",
            _ =>
                $"a.AppointmentDate {dir}, a.AppointmentTime {dir}, a.AppointmentId {dir}"
        };
    }

    public async Task<List<AppointmentModel>> GetByPatientIdAsync(long patientId)
    {
        var list = new List<AppointmentModel>();
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(AppointmentSelect + @"
WHERE a.PatientId = @PatientId
ORDER BY a.AppointmentDate DESC, a.AppointmentTime DESC", conn);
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
        using var cmd = new SqlCommand(AppointmentSelect + @"
WHERE a.DoctorId = @DoctorId
ORDER BY a.AppointmentDate DESC, a.AppointmentTime DESC", conn);
        cmd.Parameters.AddWithValue("@DoctorId", doctorId);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    public async Task<AppointmentModel?> GetByIdAsync(long appointmentId)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(AppointmentSelect + @"
WHERE a.AppointmentId = @AppointmentId", conn);
        cmd.Parameters.AddWithValue("@AppointmentId", appointmentId);
        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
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

    public async Task<bool> HasConflictAsync(int doctorId, int chamberId, DateTime date, TimeSpan time, long? excludeAppointmentId = null)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT COUNT(1)
FROM dbo.Appointments
WHERE DoctorId = @DoctorId
  AND ChamberId = @ChamberId
  AND AppointmentDate = @AppointmentDate
  AND AppointmentTime = @AppointmentTime
  AND AppointmentStatus <> 'Cancelled'
  AND (@ExcludeId IS NULL OR AppointmentId <> @ExcludeId)", conn);
        cmd.Parameters.AddWithValue("@DoctorId", doctorId);
        cmd.Parameters.AddWithValue("@ChamberId", chamberId);
        cmd.Parameters.AddWithValue("@AppointmentDate", date.Date);
        cmd.Parameters.AddWithValue("@AppointmentTime", time);
        cmd.Parameters.AddWithValue("@ExcludeId", (object?)excludeAppointmentId ?? DBNull.Value);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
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

    public async Task<int> CreateDefaultChamberAsync(int doctorId)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
INSERT INTO dbo.DoctorChambers (DoctorId, ChamberName, Address, IsActive, CreatedAt)
OUTPUT INSERTED.ChamberId
VALUES (@DoctorId, N'Main Chamber', N'Ibn Sina Diagnostic and Consultation Centre Lalbagh Ltd.', 1, SYSUTCDATETIME())", conn);
        cmd.Parameters.AddWithValue("@DoctorId", doctorId);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task<bool> DeleteAsync(long appointmentId)
    {
        using var conn = _connectionFactory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand("DELETE FROM dbo.Appointments WHERE AppointmentId = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", appointmentId);
        return await cmd.ExecuteNonQueryAsync() > 0;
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
            ModifiedBy = r.IsDBNull(r.GetOrdinal("ModifiedBy")) ? null : r.GetInt32(r.GetOrdinal("ModifiedBy")),
            DoctorName = HasColumn(r, "DoctorName") && !r.IsDBNull(r.GetOrdinal("DoctorName")) ? r.GetString(r.GetOrdinal("DoctorName")) : null,
            PatientName = HasColumn(r, "PatientName") && !r.IsDBNull(r.GetOrdinal("PatientName")) ? r.GetString(r.GetOrdinal("PatientName")) : null,
            PatientPhone = HasColumn(r, "PatientPhone") && !r.IsDBNull(r.GetOrdinal("PatientPhone")) ? r.GetString(r.GetOrdinal("PatientPhone")) : null,
            ChamberName = HasColumn(r, "ChamberName") && !r.IsDBNull(r.GetOrdinal("ChamberName")) ? r.GetString(r.GetOrdinal("ChamberName")) : null
        };
    }

    private static bool HasColumn(SqlDataReader reader, string columnName)
    {
        for (int i = 0; i < reader.FieldCount; i++)
        {
            if (reader.GetName(i).Equals(columnName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
