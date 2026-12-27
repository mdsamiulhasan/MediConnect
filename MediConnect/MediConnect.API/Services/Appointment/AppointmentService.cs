using MediConnect.API.Data;
using MediConnect.API.Repositories.Appointment;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Doctor;
using MediConnect.API.Repositories.Patient;
using MediConnect.API.Services.Notifications;
using MediConnect.API.ViewModels.Appointment;
using Microsoft.Data.SqlClient;
using AppointmentModel = MediConnect.API.Models.Appointment.Appointment;

namespace MediConnect.API.Services.Appointment;

public class AppointmentService
{
    private readonly AppointmentRepository _appointmentRepository;
    private readonly AppointmentRequestRepository _appointmentRequestRepository;
    private readonly UserRoleRepository _userRoleRepository;
    private readonly RoleMenuPermissionRepository _roleMenuPermissionRepository;
    private readonly DoctorProfileRepository _doctorProfileRepository;
    private readonly PatientRepository _patientRepository;
    private readonly NotificationService _notifications;
    private readonly DbConnectionFactory _db;

    public AppointmentService(
        AppointmentRepository appointmentRepository,
        AppointmentRequestRepository appointmentRequestRepository,
        UserRoleRepository userRoleRepository,
        RoleMenuPermissionRepository roleMenuPermissionRepository,
        DoctorProfileRepository doctorProfileRepository,
        PatientRepository patientRepository,
        NotificationService notifications,
        DbConnectionFactory db)
    {
        _appointmentRepository = appointmentRepository;
        _appointmentRequestRepository = appointmentRequestRepository;
        _userRoleRepository = userRoleRepository;
        _roleMenuPermissionRepository = roleMenuPermissionRepository;
        _doctorProfileRepository = doctorProfileRepository;
        _patientRepository = patientRepository;
        _notifications = notifications;
        _db = db;
    }

    private static bool IsSuperAdmin(List<Models.Authorization.Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase) && r.IsActive);
    private static bool IsDoctor(List<Models.Authorization.Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "DOCTOR", StringComparison.OrdinalIgnoreCase) && r.IsActive);
    private static bool IsPatient(List<Models.Authorization.Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "PATIENT", StringComparison.OrdinalIgnoreCase) && r.IsActive);

    public async Task<List<AppointmentVM>> GetAllAsync(int callerUserId, string? status = null)
    {
        if (!await _roleMenuPermissionRepository.HasMenuPermissionAsync(callerUserId, "APPOINTMENTS", "VIEW"))
            throw new UnauthorizedAccessException("Appointment view permission is required.");
        var list = await _appointmentRepository.GetAllAsync(status);
        return list.Select(Map).ToList();
    }

    /// <summary>
    /// Super-admin appointment query with API-level date filtering, search, sorting and pagination.
    /// Date ranges are resolved in Bangladesh (Asia/Dhaka) time and applied in SQL.
    /// </summary>
    public async Task<(List<AppointmentVM> Items, int TotalCount, int Page, int PageSize, int TotalPages)> QueryAsync(
        int callerUserId,
        string? status = null,
        string? dateFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? search = null,
        string? sortBy = null,
        string? sortDir = null,
        int page = 1,
        int pageSize = 0)
    {
        if (!await _roleMenuPermissionRepository.HasMenuPermissionAsync(callerUserId, "APPOINTMENTS", "VIEW"))
            throw new UnauthorizedAccessException("Appointment view permission is required.");

        var filter = BuildFilter(status, dateFilter, fromDate, toDate, search, sortBy, sortDir, page, pageSize);
        var result = await _appointmentRepository.GetFilteredAsync(filter);
        return (
            result.Items.Select(Map).ToList(),
            result.TotalCount,
            result.Page,
            result.PageSize,
            CalculateTotalPages(result.TotalCount, result.PageSize));
    }

    /// <summary>
    /// Same filtering/paging support for the role-scoped my-appointments endpoint.
    /// </summary>
    public async Task<(List<AppointmentVM> Items, int TotalCount, int Page, int PageSize, int TotalPages)> QueryMyAppointmentsAsync(
        int callerUserId,
        string? status = null,
        string? dateFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? search = null,
        string? sortBy = null,
        string? sortDir = null,
        int page = 1,
        int pageSize = 0)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        long? patientId = null;
        int? doctorId = null;

        if (IsPatient(roles))
        {
            var patient = await _patientRepository.GetByUserIdAsync(callerUserId);
            if (patient == null) return EmptyPage(pageSize);
            patientId = patient.PatientId;
        }
        else if (IsDoctor(roles))
        {
            var doctor = await _doctorProfileRepository.GetByUserIdAsync(callerUserId);
            if (doctor == null) return EmptyPage(pageSize);
            doctorId = doctor.DoctorId;
        }
        else if (!IsSuperAdmin(roles))
        {
            return EmptyPage(pageSize);
        }

        var filter = BuildFilter(status, dateFilter, fromDate, toDate, search, sortBy, sortDir, page, pageSize);
        filter.PatientId = patientId;
        filter.DoctorId = doctorId;

        var result = await _appointmentRepository.GetFilteredAsync(filter);
        return (
            result.Items.Select(Map).ToList(),
            result.TotalCount,
            result.Page,
            result.PageSize,
            CalculateTotalPages(result.TotalCount, result.PageSize));
    }

    private static (List<AppointmentVM> Items, int TotalCount, int Page, int PageSize, int TotalPages) EmptyPage(int pageSize)
    {
        var size = pageSize <= 0 ? 0 : Math.Min(pageSize, 200);
        return (new List<AppointmentVM>(), 0, 1, size, 1);
    }

    private static int CalculateTotalPages(int totalCount, int pageSize) =>
        pageSize > 0 ? Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize)) : 1;

    private static AppointmentFilterVM BuildFilter(
        string? status,
        string? dateFilter,
        DateTime? fromDate,
        DateTime? toDate,
        string? search,
        string? sortBy,
        string? sortDir,
        int page,
        int pageSize)
    {
        var mode = NormalizeDateFilterKey(dateFilter);
        var (rangeFrom, rangeToExclusive, isSingleDay) = ResolveDateRange(mode, fromDate, toDate);

        var size = pageSize <= 0 ? 0 : Math.Min(pageSize, 200);
        var sort = string.IsNullOrWhiteSpace(sortBy)
            ? (string.IsNullOrEmpty(mode) ? "createdAt" : "date")
            : sortBy.Trim();

        string direction;
        if (string.Equals(sortDir?.Trim(), "asc", StringComparison.OrdinalIgnoreCase))
            direction = "asc";
        else if (string.Equals(sortDir?.Trim(), "desc", StringComparison.OrdinalIgnoreCase))
            direction = "desc";
        else
            direction = isSingleDay ? "asc" : "desc";

        return new AppointmentFilterVM
        {
            Status = status,
            FromDate = rangeFrom,
            ToDateExclusive = rangeToExclusive,
            Search = search,
            SortBy = sort,
            SortDir = direction,
            Page = Math.Max(1, page),
            PageSize = size
        };
    }

    private static string NormalizeDateFilterKey(string? dateFilter)
    {
        if (string.IsNullOrWhiteSpace(dateFilter)) return string.Empty;
        var compact = new string(dateFilter.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        return compact switch
        {
            "today" => "today",
            "yesterday" => "yesterday",
            "last7" or "last7days" or "7days" or "lastseven" => "last7",
            "thismonth" or "month" or "currentmonth" => "thismonth",
            "all" or "alldates" or "alltime" => "all",
            "custom" or "customrange" or "range" or "date" or "daterange" => "custom",
            _ => "today"
        };
    }

    private static (DateTime? FromDate, DateTime? ToDateExclusive, bool IsSingleDay) ResolveDateRange(
        string mode,
        DateTime? fromDate,
        DateTime? toDate)
    {
        var today = BangladeshTime.Today;

        switch (mode)
        {
            case "":
            case "all":
                return (null, null, false);

            case "today":
                return (today, today.AddDays(1), true);

            case "yesterday":
                var yesterday = today.AddDays(-1);
                return (yesterday, today, true);

            case "last7":
                return (today.AddDays(-6), today.AddDays(1), false);

            case "thismonth":
                var monthStart = new DateTime(today.Year, today.Month, 1);
                return (monthStart, monthStart.AddMonths(1), false);

            case "custom":
                if (!fromDate.HasValue && !toDate.HasValue)
                    throw new ArgumentException("Custom date range requires fromDate and toDate.");

                var from = fromDate?.Date;
                var to = toDate?.Date;
                if (from.HasValue && to.HasValue && from.Value > to.Value)
                    throw new ArgumentException("From date cannot be after to date.");

                var toExclusive = to.HasValue ? to.Value.AddDays(1) : (DateTime?)null;
                var singleDay = from.HasValue && to.HasValue && from.Value == to.Value;
                return (from, toExclusive, singleDay);

            default:
                return (today, today.AddDays(1), true);
        }
    }

    public async Task<List<AppointmentVM>> GetMyAppointmentsAsync(int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (IsPatient(roles))
        {
            var patient = await _patientRepository.GetByUserIdAsync(callerUserId);
            if (patient == null) return new List<AppointmentVM>();
            var list = await _appointmentRepository.GetByPatientIdAsync(patient.PatientId);
            return list.Select(Map).ToList();
        }
        if (IsDoctor(roles))
        {
            var doctor = await _doctorProfileRepository.GetByUserIdAsync(callerUserId);
            if (doctor == null) return new List<AppointmentVM>();
            var list = await _appointmentRepository.GetByDoctorIdAsync(doctor.DoctorId);
            return list.Select(Map).ToList();
        }
        if (IsSuperAdmin(roles))
        {
            var list = await _appointmentRepository.GetAllAsync();
            return list.Select(Map).ToList();
        }
        return new List<AppointmentVM>();
    }

    public async Task<AppointmentVM?> GetByIdAsync(long id, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        var appt = await _appointmentRepository.GetByIdAsync(id);
        if (appt == null) return null;

        if (IsSuperAdmin(roles) || await _roleMenuPermissionRepository.HasMenuPermissionAsync(callerUserId, "APPOINTMENTS", "VIEW")) return Map(appt);

        if (IsPatient(roles))
        {
            var patient = await _patientRepository.GetByUserIdAsync(callerUserId);
            if (patient != null && appt.PatientId == patient.PatientId) return Map(appt);
            throw new UnauthorizedAccessException("Not allowed.");
        }
        if (IsDoctor(roles))
        {
            var doctor = await _doctorProfileRepository.GetByUserIdAsync(callerUserId);
            if (doctor != null && appt.DoctorId == doctor.DoctorId) return Map(appt);
            throw new UnauthorizedAccessException("Not allowed.");
        }
        throw new UnauthorizedAccessException("Not allowed.");
    }

    public async Task<(bool Success, string Message, long? Id)> CreateAsync(CreateAppointmentVM req, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsPatient(roles) && !IsSuperAdmin(roles))
            return (false, "Only Patient or Super Admin can create appointments.", null);

        long patientId;
        if (IsPatient(roles))
        {
            var patient = await _patientRepository.GetByUserIdAsync(callerUserId);
            if (patient == null) return (false, "Patient profile not found.", null);
            patientId = patient.PatientId;
        }
        else
        {
            return (false, "Super Admin create requires additional fields (not implemented in this pass).", null);
        }

        if (await _appointmentRepository.HasConflictAsync(req.DoctorId, req.ChamberId, req.AppointmentDate, req.AppointmentTime))
            return (false, "Selected slot is not available (conflict).", null);

        var appt = new AppointmentModel
        {
            DoctorId = req.DoctorId,
            PatientId = patientId,
            ChamberId = req.ChamberId,
            AppointmentDate = req.AppointmentDate,
            AppointmentTime = req.AppointmentTime,
            ProblemDescription = req.ProblemDescription,
            BookingSource = "Website"
        };
        var id = await _appointmentRepository.CreateAsync(appt, callerUserId);
        await _notifications.AppointmentCreatedAsync(id, callerUserId);
        return (true, "Appointment created.", id);
    }

    public async Task<(bool Success, string Message)> UpdateStatusAsync(long id, string status, int callerUserId, string? notes)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        var appt = await _appointmentRepository.GetByIdAsync(id);
        if (appt == null) return (false, "Appointment not found.");

        var normalizedStatus = (status ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedStatus))
            return (false, "Status is required.");

        // No-op / duplicate submit guard
        if (string.Equals(appt.AppointmentStatus, normalizedStatus, StringComparison.OrdinalIgnoreCase))
            return (true, "Appointment status is already up to date.");

        var isSuperAdmin = IsSuperAdmin(roles);
        var canManageAppointments = await _roleMenuPermissionRepository.HasMenuPermissionAsync(callerUserId, "APPOINTMENTS", "EDIT");
        var isDoctor = IsDoctor(roles);
        var isPatient = IsPatient(roles);

        if (isPatient)
        {
            if (normalizedStatus != "Cancelled") return (false, "Patients can only cancel.");
            if (appt.AppointmentStatus != "Pending") return (false, "Only Pending appointments can be cancelled by patient.");
            var patient = await _patientRepository.GetByUserIdAsync(callerUserId);
            if (patient == null || appt.PatientId != patient.PatientId) return (false, "Not allowed.");
        }
        else if (isDoctor)
        {
            var doctor = await _doctorProfileRepository.GetByUserIdAsync(callerUserId);
            if (doctor == null || appt.DoctorId != doctor.DoctorId) return (false, "Not allowed.");
            if (appt.AppointmentStatus == "Pending" && (normalizedStatus == "Confirmed" || normalizedStatus == "Cancelled")) { }
            else if (appt.AppointmentStatus == "Confirmed" && (normalizedStatus == "Completed" || normalizedStatus == "NoShow" || normalizedStatus == "Cancelled")) { }
            else return (false, "Invalid status transition for Doctor.");
        }
        else if (!isSuperAdmin && !canManageAppointments)
        {
            return (false, "Not allowed.");
        }

        var linkedRequest = await _appointmentRequestRepository.GetByAppointmentIdAsync(id);
        var mappedRequestStatus = MapToRequestStatus(normalizedStatus);

        using var conn = _db.GetConnection();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            using (var cmd = new SqlCommand(@"
UPDATE dbo.Appointments
SET AppointmentStatus = @Status,
    Notes = COALESCE(@Notes, Notes),
    ModifiedAt = SYSUTCDATETIME(),
    ModifiedBy = @ModifiedBy
WHERE AppointmentId = @AppointmentId", conn, tx))
            {
                cmd.Parameters.AddWithValue("@Status", normalizedStatus);
                cmd.Parameters.AddWithValue("@Notes", (object?)notes ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ModifiedBy", callerUserId);
                cmd.Parameters.AddWithValue("@AppointmentId", id);
                var affected = await cmd.ExecuteNonQueryAsync();
                if (affected == 0) throw new InvalidOperationException("Appointment update failed.");
            }

            if (linkedRequest != null && !string.IsNullOrWhiteSpace(mappedRequestStatus))
            {
                // Avoid conflicting status: sync linked request to mapped status.
                if (!string.Equals(linkedRequest.Status, mappedRequestStatus, StringComparison.OrdinalIgnoreCase))
                {
                    using var cmdReq = new SqlCommand(@"
UPDATE dbo.AppointmentRequests
SET Status = @Status,
    AdminNotes = COALESCE(@Notes, AdminNotes),
    AppointmentId = @AppointmentId,
    UpdatedAt = SYSUTCDATETIME()
WHERE AppointmentRequestId = @RequestId", conn, tx);
                    cmdReq.Parameters.AddWithValue("@Status", mappedRequestStatus);
                    cmdReq.Parameters.AddWithValue("@Notes", (object?)notes ?? DBNull.Value);
                    cmdReq.Parameters.AddWithValue("@AppointmentId", id);
                    cmdReq.Parameters.AddWithValue("@RequestId", linkedRequest.AppointmentRequestId);
                    await cmdReq.ExecuteNonQueryAsync();
                }
                else if (!string.IsNullOrWhiteSpace(notes))
                {
                    using var cmdReqNotes = new SqlCommand(@"
UPDATE dbo.AppointmentRequests
SET AdminNotes = @Notes,
    AppointmentId = @AppointmentId,
    UpdatedAt = SYSUTCDATETIME()
WHERE AppointmentRequestId = @RequestId", conn, tx);
                    cmdReqNotes.Parameters.AddWithValue("@Notes", notes);
                    cmdReqNotes.Parameters.AddWithValue("@AppointmentId", id);
                    cmdReqNotes.Parameters.AddWithValue("@RequestId", linkedRequest.AppointmentRequestId);
                    await cmdReqNotes.ExecuteNonQueryAsync();
                }
            }

            tx.Commit();
        }
        catch
        {
            try { tx.Rollback(); } catch { }
            return (false, "Status update failed. Appointment and request were not partially updated.");
        }

        if (!string.Equals(appt.AppointmentStatus, normalizedStatus, StringComparison.OrdinalIgnoreCase))
            await _notifications.AppointmentStatusChangedAsync(id, normalizedStatus, callerUserId);

        return (true, linkedRequest == null
            ? "Status updated."
            : "Status updated and linked appointment request synchronized.");
    }

    private static string? MapToRequestStatus(string appointmentStatus)
    {
        return appointmentStatus.Trim() switch
        {
            var s when s.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) => "Confirmed",
            var s when s.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) => "Cancelled",
            var s when s.Equals("Rejected", StringComparison.OrdinalIgnoreCase) => "Rejected", // defensive; appointment table may not allow it
            var s when s.Equals("Pending", StringComparison.OrdinalIgnoreCase) => "Pending",
            var s when s.Equals("Completed", StringComparison.OrdinalIgnoreCase) => "Completed",
            var s when s.Equals("NoShow", StringComparison.OrdinalIgnoreCase) => "Cancelled",
            var s when s.Equals("Rescheduled", StringComparison.OrdinalIgnoreCase) => "Pending",
            _ => null // unknown/custom status: do not force conflicting request update
        };
    }

    private static AppointmentVM Map(AppointmentModel a) => new AppointmentVM
    {
        AppointmentId = a.AppointmentId,
        AppointmentNo = a.AppointmentNo,
        DoctorId = a.DoctorId,
        PatientId = a.PatientId,
        ChamberId = a.ChamberId,
        AppointmentDate = a.AppointmentDate,
        AppointmentTime = a.AppointmentTime,
        ProblemDescription = a.ProblemDescription,
        AppointmentStatus = a.AppointmentStatus,
        BookingSource = a.BookingSource,
        Notes = a.Notes,
        CreatedAt = a.CreatedAt,
        DoctorName = a.DoctorName,
        PatientName = a.PatientName,
        PatientPhone = a.PatientPhone,
        ChamberName = a.ChamberName
    };
}
