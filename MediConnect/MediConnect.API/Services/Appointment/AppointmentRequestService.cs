using MediConnect.API.Data;
using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Appointment;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Patient;
using MediConnect.API.ViewModels.Appointment;
using Microsoft.Data.SqlClient;
using AppointmentRequestModel = MediConnect.API.Models.Appointment.AppointmentRequest;
using AppointmentModel = MediConnect.API.Models.Appointment.Appointment;
using PatientModel = MediConnect.API.Models.Patient.Patient;

namespace MediConnect.API.Services.Appointment;

public class AppointmentRequestService
{
    private readonly AppointmentRequestRepository _repo;
    private readonly AppointmentRepository _appointmentRepository;
    private readonly PatientRepository _patientRepository;
    private readonly UserRoleRepository _userRoleRepository;
    private readonly DbConnectionFactory _db;
    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        { "Pending", "Confirmed", "Rejected", "Completed", "Cancelled" };

    public AppointmentRequestService(
        AppointmentRequestRepository repo,
        AppointmentRepository appointmentRepository,
        PatientRepository patientRepository,
        UserRoleRepository userRoleRepository,
        DbConnectionFactory db)
    {
        _repo = repo;
        _appointmentRepository = appointmentRepository;
        _patientRepository = patientRepository;
        _userRoleRepository = userRoleRepository;
        _db = db;
    }

    private static bool IsSuperAdmin(List<Role> roles) => roles.Any(r => r.IsActive && string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase));

    public async Task<(bool Ok, string? Error, List<AppointmentRequestVM>? Data)> GetAllAsync(int callerUserId, string? status, string? search, DateTime? fromDate = null, DateTime? toDate = null)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.", null);
        var list = await _repo.GetAllAsync(status, search, fromDate, toDate);
        return (true, null, list.Select(Map).ToList());
    }

    public async Task<(bool Ok, string? Error, AppointmentRequestVM? Data)> GetByIdAsync(long id, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.", null);
        var item = await _repo.GetByIdAsync(id);
        if (item == null) return (false, "Appointment request not found.", null);
        return (true, null, Map(item));
    }

    public async Task<(bool Ok, string Message, long? Id)> CreatePublicAsync(AppointmentRequestModel req)
    {
        if (string.IsNullOrWhiteSpace(req.PatientName) || string.IsNullOrWhiteSpace(req.PhoneNumber))
            return (false, "Name and phone number are required.", null);
        if (req.AppointmentDate.HasValue && req.AppointmentDate.Value.Date < DateTime.UtcNow.Date)
            return (false, "Appointment date cannot be in the past.", null);

        req.PatientName = req.PatientName.Trim();
        req.PhoneNumber = req.PhoneNumber.Trim();
        req.EmailAddress = string.IsNullOrWhiteSpace(req.EmailAddress) ? null : req.EmailAddress.Trim();
        req.PreferredTime = string.IsNullOrWhiteSpace(req.PreferredTime) ? null : req.PreferredTime.Trim();
        req.Problem = string.IsNullOrWhiteSpace(req.Problem) ? null : req.Problem.Trim();
        req.Status = "Pending";

        var id = await _repo.CreateAsync(req);
        return (true, "Appointment request submitted successfully. We will contact you to confirm.", id);
    }

    public async Task<(bool Ok, string Message)> UpdateStatusAsync(long id, int callerUserId, string status, string? adminNotes)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.");
        return await UpdateStatusCoreAsync(id, callerUserId, status, adminNotes);
    }

    public async Task<(bool Ok, string Message, int Confirmed, int Skipped, int Failed)> BulkConfirmAsync(int callerUserId, List<long> ids)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.", 0, 0, 0);

        var uniqueIds = ids?.Where(x => x > 0).Distinct().ToList() ?? new List<long>();
        if (uniqueIds.Count == 0) return (false, "Select at least one appointment request.", 0, 0, 0);

        var confirmed = 0;
        var skipped = 0;
        var failed = 0;
        var errors = new List<string>();

        foreach (var id in uniqueIds)
        {
            var (ok, message) = await UpdateStatusCoreAsync(id, callerUserId, "Confirmed", null);
            if (ok)
            {
                if (string.Equals(message, "Appointment request is already up to date.", StringComparison.OrdinalIgnoreCase))
                    skipped++;
                else
                    confirmed++;
            }
            else
            {
                failed++;
                if (errors.Count < 3) errors.Add($"#{id}: {message}");
            }
        }

        if (confirmed == 0 && skipped == 0 && failed > 0)
            return (false, "No appointment requests were confirmed. " + string.Join(" | ", errors), 0, 0, failed);

        var summary = $"Confirmed: {confirmed}, Skipped: {skipped}, Failed: {failed}.";
        if (errors.Count > 0) summary += " " + string.Join(" | ", errors);
        return (true, summary, confirmed, skipped, failed);
    }

    private async Task<(bool Ok, string Message)> UpdateStatusCoreAsync(long id, int callerUserId, string status, string? adminNotes)
    {
        var normalized = status?.Trim() ?? string.Empty;
        if (!AllowedStatuses.Contains(normalized))
            return (false, "Invalid status.");
        normalized = AllowedStatuses.First(s => s.Equals(normalized, StringComparison.OrdinalIgnoreCase));

        var existing = await _repo.GetByIdAsync(id);
        if (existing == null) return (false, "Appointment request not found.");

        var notes = string.IsNullOrWhiteSpace(adminNotes) ? existing.AdminNotes : adminNotes.Trim();

        using var conn = _db.GetConnection();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            // Lock the request row to prevent duplicate appointment creation on concurrent confirmations.
            long? appointmentId = existing.AppointmentId;
            string currentStatus = existing.Status;
            using (var lockCmd = new SqlCommand(@"
SELECT AppointmentId, Status
FROM dbo.AppointmentRequests WITH (UPDLOCK, HOLDLOCK)
WHERE AppointmentRequestId = @Id", conn, tx))
            {
                lockCmd.Parameters.AddWithValue("@Id", id);
                using var lr = await lockCmd.ExecuteReaderAsync();
                if (!await lr.ReadAsync()) throw new InvalidOperationException("Appointment request not found.");
                appointmentId = lr.IsDBNull(0) ? null : lr.GetInt64(0);
                currentStatus = lr.GetString(1);
            }

            if (string.Equals(currentStatus, normalized, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(existing.AdminNotes ?? string.Empty, (notes ?? string.Empty), StringComparison.Ordinal))
            {
                tx.Commit();
                return (true, "Appointment request is already up to date.");
            }

            if (normalized == "Confirmed")
            {
                if (appointmentId.HasValue)
                {
                    await UpdateAppointmentStatusTx(conn, tx, appointmentId.Value, "Confirmed", callerUserId, notes);
                }
                else
                {
                    appointmentId = await CreateAppointmentForRequestTx(conn, tx, existing, callerUserId, notes);
                }
            }
            else if (normalized == "Cancelled" || normalized == "Rejected" || normalized == "Pending" || normalized == "Completed")
            {
                // Appointment table CHECK constraint does not allow 'Rejected'; map request Rejected -> appointment Cancelled.
                var apptStatus = normalized == "Rejected" ? "Cancelled" : normalized;
                if (appointmentId.HasValue)
                {
                    await UpdateAppointmentStatusTx(conn, tx, appointmentId.Value, apptStatus, callerUserId, notes);
                }
                else if ((normalized == "Cancelled" || normalized == "Rejected") && string.Equals(existing.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
                {
                    // best-effort fallback for old linked rows without AppointmentId
                    var linkedId = await FindLinkedAppointmentIdTx(conn, tx, existing.AppointmentRequestId);
                    if (linkedId.HasValue)
                    {
                        await UpdateAppointmentStatusTx(conn, tx, linkedId.Value, apptStatus, callerUserId, notes);
                        appointmentId = linkedId;
                    }
                }
            }

            using (var cmd = new SqlCommand(@"
UPDATE dbo.AppointmentRequests
SET Status = @Status,
    AdminNotes = @AdminNotes,
    AppointmentId = @AppointmentId,
    UpdatedAt = SYSUTCDATETIME()
WHERE AppointmentRequestId = @Id", conn, tx))
            {
                cmd.Parameters.AddWithValue("@Id", id);
                cmd.Parameters.AddWithValue("@Status", normalized);
                cmd.Parameters.AddWithValue("@AdminNotes", (object?)notes ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@AppointmentId", (object?)appointmentId ?? DBNull.Value);
                var affected = await cmd.ExecuteNonQueryAsync();
                if (affected == 0) throw new InvalidOperationException("Appointment request update failed.");
            }

            tx.Commit();
            return (true, $"Appointment request {normalized.ToLower()}.");
        }
        catch (Exception ex)
        {
            try { tx.Rollback(); } catch { }
            return (false, ex is InvalidOperationException ? ex.Message : "Update failed. No partial status change was saved.");
        }
    }

    private async Task<long> CreateAppointmentForRequestTx(SqlConnection conn, SqlTransaction tx, AppointmentRequestModel req, int callerUserId, string? notes)
    {
        var doctorId = req.DoctorId;
        if (!doctorId.HasValue || doctorId.Value <= 0)
        {
            doctorId = await GetSingleActiveDoctorIdTx(conn, tx);
        }
        if (!doctorId.HasValue || doctorId.Value <= 0)
            throw new InvalidOperationException("Select/assign a doctor before confirming (request has no doctor).");

        int chamberId = req.ChamberId ?? 0;
        if (chamberId <= 0)
        {
            chamberId = await GetOrCreateDefaultChamberIdTx(conn, tx, doctorId.Value);
        }

        var patientId = await FindOrCreatePatientIdTx(conn, tx, req, callerUserId);
        var apptDate = req.AppointmentDate?.Date ?? DateTime.Today;
        var apptTime = ParsePreferredTime(req.PreferredTime);

        if (await HasConflictTx(conn, tx, doctorId.Value, chamberId, apptDate, apptTime, null))
            apptTime = apptTime.Add(TimeSpan.FromMinutes(1));

        long appointmentId;
        using (var cmd = new SqlCommand(@"
INSERT INTO dbo.Appointments (AppointmentNo, DoctorId, PatientId, ChamberId, AppointmentDate, AppointmentTime, ProblemDescription, AppointmentStatus, BookingSource, Notes, CreatedBy)
OUTPUT INSERTED.AppointmentId
VALUES (CONCAT('APT-', FORMAT(SYSUTCDATETIME(),'yyyyMMddHHmmssfff')), @DoctorId, @PatientId, @ChamberId, @AppointmentDate, @AppointmentTime, @ProblemDescription, 'Confirmed', 'Website', @Notes, @CreatedBy)", conn, tx))
        {
            cmd.Parameters.AddWithValue("@DoctorId", doctorId.Value);
            cmd.Parameters.AddWithValue("@PatientId", patientId);
            cmd.Parameters.AddWithValue("@ChamberId", chamberId);
            cmd.Parameters.AddWithValue("@AppointmentDate", apptDate);
            cmd.Parameters.AddWithValue("@AppointmentTime", apptTime);
            cmd.Parameters.AddWithValue("@ProblemDescription", (object?)req.Problem ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Notes", (object?)(notes ?? $"Created from website appointment request #{req.AppointmentRequestId}") ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CreatedBy", callerUserId);
            appointmentId = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        // avoid duplicate link
        using (var check = new SqlCommand("SELECT COUNT(1) FROM dbo.AppointmentRequests WHERE AppointmentId = @AppointmentId AND AppointmentRequestId <> @RequestId", conn, tx))
        {
            check.Parameters.AddWithValue("@AppointmentId", appointmentId);
            check.Parameters.AddWithValue("@RequestId", req.AppointmentRequestId);
            var count = Convert.ToInt32(await check.ExecuteScalarAsync());
            if (count > 0) throw new InvalidOperationException("Linked appointment already exists for another request.");
        }

        return appointmentId;
    }

    private static async Task UpdateAppointmentStatusTx(SqlConnection conn, SqlTransaction tx, long appointmentId, string status, int callerUserId, string? notes)
    {
        using var cmd = new SqlCommand(@"
UPDATE dbo.Appointments
SET AppointmentStatus = @Status,
    Notes = COALESCE(@Notes, Notes),
    ModifiedAt = SYSUTCDATETIME(),
    ModifiedBy = @ModifiedBy
WHERE AppointmentId = @AppointmentId", conn, tx);
        cmd.Parameters.AddWithValue("@Status", status);
        cmd.Parameters.AddWithValue("@Notes", (object?)notes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ModifiedBy", callerUserId);
        cmd.Parameters.AddWithValue("@AppointmentId", appointmentId);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<int?> GetSingleActiveDoctorIdTx(SqlConnection conn, SqlTransaction tx)
    {
        using var cmd = new SqlCommand("SELECT TOP 2 DoctorId FROM dbo.DoctorProfiles WHERE IsActive = 1 ORDER BY DoctorId", conn, tx);
        var ids = new List<int>();
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) ids.Add(r.GetInt32(0));
        return ids.Count == 1 ? ids[0] : null;
    }

    private static async Task<int> GetOrCreateDefaultChamberIdTx(SqlConnection conn, SqlTransaction tx, int doctorId)
    {
        using (var get = new SqlCommand("SELECT TOP 1 ChamberId FROM dbo.DoctorChambers WHERE DoctorId=@DoctorId AND IsActive=1 ORDER BY ChamberId", conn, tx))
        {
            get.Parameters.AddWithValue("@DoctorId", doctorId);
            var existing = await get.ExecuteScalarAsync();
            if (existing != null && existing != DBNull.Value) return Convert.ToInt32(existing);
        }

        using var create = new SqlCommand(@"
INSERT INTO dbo.DoctorChambers (DoctorId, ChamberName, Address, IsActive, CreatedAt)
OUTPUT INSERTED.ChamberId
VALUES (@DoctorId, N'Main Chamber', N'Ibn Sina Diagnostic and Consultation Centre Lalbagh Ltd.', 1, SYSUTCDATETIME())", conn, tx);
        create.Parameters.AddWithValue("@DoctorId", doctorId);
        return Convert.ToInt32(await create.ExecuteScalarAsync());
    }

    private static async Task<long> FindOrCreatePatientIdTx(SqlConnection conn, SqlTransaction tx, AppointmentRequestModel req, int createdBy)
    {
        using (var find = new SqlCommand("SELECT TOP 1 PatientId FROM dbo.Patients WHERE Phone = @Phone ORDER BY PatientId DESC", conn, tx))
        {
            find.Parameters.AddWithValue("@Phone", req.PhoneNumber.Trim());
            var existing = await find.ExecuteScalarAsync();
            if (existing != null && existing != DBNull.Value) return Convert.ToInt64(existing);
        }

        string code;
        using (var next = new SqlCommand(@"
SELECT 'P-' + RIGHT('0000' + CONVERT(VARCHAR(10),
    ISNULL(MAX(TRY_CAST(SUBSTRING(PatientCode, 3, 20) AS INT)), 0) + 1), 4)
FROM dbo.Patients
WHERE PatientCode LIKE 'P-[0-9]%'", conn, tx))
        {
            code = (string)(await next.ExecuteScalarAsync())!;
        }

        using var create = new SqlCommand(@"
INSERT INTO dbo.Patients (PatientCode, PatientName, Gender, DateOfBirth, Phone, Email, Address, EmergencyContactName, EmergencyContactPhone, CreatedAt, CreatedBy, IsActive, UserId)
OUTPUT INSERTED.PatientId
VALUES (@PatientCode, @PatientName, NULL, NULL, @Phone, @Email, NULL, NULL, NULL, SYSUTCDATETIME(), @CreatedBy, 1, NULL)", conn, tx);
        create.Parameters.AddWithValue("@PatientCode", code);
        create.Parameters.AddWithValue("@PatientName", req.PatientName.Trim());
        create.Parameters.AddWithValue("@Phone", req.PhoneNumber.Trim());
        create.Parameters.AddWithValue("@Email", (object?)req.EmailAddress ?? DBNull.Value);
        create.Parameters.AddWithValue("@CreatedBy", createdBy);
        return Convert.ToInt64(await create.ExecuteScalarAsync());
    }

    private static async Task<bool> HasConflictTx(SqlConnection conn, SqlTransaction tx, int doctorId, int chamberId, DateTime date, TimeSpan time, long? excludeAppointmentId)
    {
        using var cmd = new SqlCommand(@"
SELECT COUNT(1)
FROM dbo.Appointments
WHERE DoctorId = @DoctorId
  AND ChamberId = @ChamberId
  AND AppointmentDate = @AppointmentDate
  AND AppointmentTime = @AppointmentTime
  AND AppointmentStatus <> 'Cancelled'
  AND (@ExcludeId IS NULL OR AppointmentId <> @ExcludeId)", conn, tx);
        cmd.Parameters.AddWithValue("@DoctorId", doctorId);
        cmd.Parameters.AddWithValue("@ChamberId", chamberId);
        cmd.Parameters.AddWithValue("@AppointmentDate", date.Date);
        cmd.Parameters.AddWithValue("@AppointmentTime", time);
        cmd.Parameters.AddWithValue("@ExcludeId", (object?)excludeAppointmentId ?? DBNull.Value);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
    }

    private static async Task<long?> FindLinkedAppointmentIdTx(SqlConnection conn, SqlTransaction tx, long requestId)
    {
        using var cmd = new SqlCommand(@"
SELECT TOP 1 AppointmentId
FROM dbo.Appointments
WHERE Notes LIKE @Pattern
ORDER BY AppointmentId DESC", conn, tx);
        cmd.Parameters.AddWithValue("@Pattern", $"%website appointment request #{requestId}%");
        var val = await cmd.ExecuteScalarAsync();
        return val == null || val == DBNull.Value ? null : Convert.ToInt64(val);
    }

    private static TimeSpan ParsePreferredTime(string? preferredTime)
    {
        if (string.IsNullOrWhiteSpace(preferredTime)) return new TimeSpan(9, 0, 0);
        var text = preferredTime.Trim();
        var dash = text.IndexOf('-');
        var first = dash > 0 ? text.Substring(0, dash).Trim() : text;
        if (DateTime.TryParse(first, out var dt)) return dt.TimeOfDay;
        if (TimeSpan.TryParse(first, out var ts)) return ts;
        return new TimeSpan(9, 0, 0);
    }

    private static AppointmentRequestVM Map(AppointmentRequestModel r) => new()
    {
        AppointmentRequestId = r.AppointmentRequestId,
        DoctorId = r.DoctorId,
        ChamberId = r.ChamberId,
        PatientName = r.PatientName,
        PhoneNumber = r.PhoneNumber,
        EmailAddress = r.EmailAddress,
        AppointmentDate = r.AppointmentDate,
        PreferredTime = r.PreferredTime,
        Problem = r.Problem,
        Status = r.Status,
        AdminNotes = r.AdminNotes,
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt,
        DoctorName = r.DoctorName,
        ChamberName = r.ChamberName
    };
}
