using MediConnect.API.Repositories.Appointment;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Doctor;
using MediConnect.API.Repositories.Patient;
using MediConnect.API.Services.Notifications;
using MediConnect.API.ViewModels.Appointment;
using AppointmentModel = MediConnect.API.Models.Appointment.Appointment;

namespace MediConnect.API.Services.Appointment;

public class AppointmentService
{
    private readonly AppointmentRepository _appointmentRepository;
    private readonly UserRoleRepository _userRoleRepository;
    private readonly DoctorProfileRepository _doctorProfileRepository;
    private readonly PatientRepository _patientRepository;
    private readonly NotificationService _notifications;

    public AppointmentService(
        AppointmentRepository appointmentRepository,
        UserRoleRepository userRoleRepository,
        DoctorProfileRepository doctorProfileRepository,
        PatientRepository patientRepository,
        NotificationService notifications)
    {
        _appointmentRepository = appointmentRepository;
        _userRoleRepository = userRoleRepository;
        _doctorProfileRepository = doctorProfileRepository;
        _patientRepository = patientRepository;
        _notifications = notifications;
    }

    private static bool IsSuperAdmin(List<Models.Authorization.Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase) && r.IsActive);
    private static bool IsDoctor(List<Models.Authorization.Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "DOCTOR", StringComparison.OrdinalIgnoreCase) && r.IsActive);
    private static bool IsPatient(List<Models.Authorization.Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "PATIENT", StringComparison.OrdinalIgnoreCase) && r.IsActive);

    public async Task<List<AppointmentVM>> GetAllAsync(int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) throw new UnauthorizedAccessException("Only Super Admin can view all appointments.");
        var list = await _appointmentRepository.GetAllAsync();
        return list.Select(Map).ToList();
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

        if (IsSuperAdmin(roles)) return Map(appt);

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
            // Super Admin create not fully specified; require patient context - for now reject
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

        var isSuperAdmin = IsSuperAdmin(roles);
        var isDoctor = IsDoctor(roles);
        var isPatient = IsPatient(roles);

        // Basic transitions (simplified)
        if (isPatient)
        {
            if (status != "Cancelled") return (false, "Patients can only cancel.");
            if (appt.AppointmentStatus != "Pending") return (false, "Only Pending appointments can be cancelled by patient.");
            var patient = await _patientRepository.GetByUserIdAsync(callerUserId);
            if (patient == null || appt.PatientId != patient.PatientId) return (false, "Not allowed.");
        }
        else if (isDoctor)
        {
            var doctor = await _doctorProfileRepository.GetByUserIdAsync(callerUserId);
            if (doctor == null || appt.DoctorId != doctor.DoctorId) return (false, "Not allowed.");
            if (appt.AppointmentStatus == "Pending" && (status == "Confirmed" || status == "Cancelled"))
            { /* ok */ }
            else if (appt.AppointmentStatus == "Confirmed" && (status == "Completed" || status == "NoShow" || status == "Cancelled"))
            { /* ok */ }
            else return (false, "Invalid status transition for Doctor.");
        }
        else if (!isSuperAdmin)
        {
            return (false, "Not allowed.");
        }

        var ok = await _appointmentRepository.UpdateStatusAsync(id, status, callerUserId, notes);
        if (ok && !string.Equals(appt.AppointmentStatus, status, StringComparison.OrdinalIgnoreCase))
            await _notifications.AppointmentStatusChangedAsync(id, status, callerUserId);
        return ok ? (true, "Status updated.") : (false, "Update failed.");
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
        CreatedAt = a.CreatedAt
    };
}
