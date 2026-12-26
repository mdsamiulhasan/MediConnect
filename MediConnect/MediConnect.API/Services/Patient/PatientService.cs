using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Patient;
using MediConnect.API.ViewModels.Patient;
using Microsoft.Data.SqlClient;
using PatientModel = MediConnect.API.Models.Patient.Patient;

namespace MediConnect.API.Services.Patient;

public class PatientService
{
    private readonly PatientRepository _patientRepository;
    private readonly UserRoleRepository _userRoleRepository;

    public PatientService(PatientRepository patientRepository, UserRoleRepository userRoleRepository)
    {
        _patientRepository = patientRepository;
        _userRoleRepository = userRoleRepository;
    }

    private static bool IsSuperAdmin(List<Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase) && r.IsActive);

    private static bool IsPatient(List<Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "PATIENT", StringComparison.OrdinalIgnoreCase) && r.IsActive);

    public async Task<List<PatientProfileVM>> GetAllAsync(int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles))
        {
            throw new UnauthorizedAccessException("Only Super Admin can view all patients.");
        }
        var list = await _patientRepository.GetAllAsync();
        return list.Select(Map).ToList();
    }

    public async Task<PatientProfileVM?> GetByIdAsync(long patientId, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        var patient = await _patientRepository.GetByIdAsync(patientId);
        if (patient == null) return null;

        if (IsSuperAdmin(roles)) return Map(patient);
        if (IsPatient(roles) && patient.UserId == callerUserId) return Map(patient);

        throw new UnauthorizedAccessException("You are not allowed to view this patient profile.");
    }

    public async Task<PatientProfileVM?> GetMyProfileAsync(int callerUserId)
    {
        var patient = await _patientRepository.GetByUserIdAsync(callerUserId);
        return patient == null ? null : Map(patient);
    }

    public async Task<(bool Success, string Message, PatientProfileVM? Data)> CreateAsync(CreatePatientVM request, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles))
        {
            return (false, "Only Super Admin can create patient profiles.", null);
        }

        if (request.UserId.HasValue && await _patientRepository.ExistsByUserIdAsync(request.UserId.Value))
        {
            return (false, "A patient profile already exists for this user.", null);
        }

        var entity = new PatientModel
        {
            PatientName = request.PatientName.Trim(),
            Gender = string.IsNullOrWhiteSpace(request.Gender) ? null : request.Gender.Trim(),
            DateOfBirth = request.DateOfBirth,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
            EmergencyContactName = string.IsNullOrWhiteSpace(request.EmergencyContactName) ? null : request.EmergencyContactName.Trim(),
            EmergencyContactPhone = string.IsNullOrWhiteSpace(request.EmergencyContactPhone) ? null : request.EmergencyContactPhone.Trim(),
            IsActive = request.IsActive,
            UserId = request.UserId
        };

        // Patient code is generated server-side (P-0001, P-0002, ...). Retry if a
        // concurrent create grabs the same code before this request inserts.
        long id = 0;
        for (var attempt = 1; ; attempt++)
        {
            entity.PatientCode = await _patientRepository.GenerateNextPatientCodeAsync();
            try
            {
                id = await _patientRepository.CreateAsync(entity, callerUserId);
                break;
            }
            catch (SqlException ex) when ((ex.Number == 2601 || ex.Number == 2627) && attempt < 5)
            {
                // Unique-code collision from a concurrent insert; try the next code.
            }
        }

        var created = await _patientRepository.GetByIdAsync(id);
        return (true, "Patient profile created successfully.", created == null ? null : Map(created));
    }

    public async Task<(bool Success, string Message)> UpdateAsync(long patientId, UpdatePatientVM request, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        var existing = await _patientRepository.GetByIdAsync(patientId);
        if (existing == null) return (false, "Patient profile not found.");

        var isSuperAdmin = IsSuperAdmin(roles);
        var isPatientRole = IsPatient(roles);

        if (!isSuperAdmin && !(isPatientRole && existing.UserId == callerUserId))
        {
            return (false, "You are not allowed to update this patient profile.");
        }

        // Patient (non-superadmin) can update permitted fields only (same fields in UpdatePatientVM here) — spec says "update their own permitted profile fields only"
        existing.PatientName = request.PatientName.Trim();
        existing.Gender = string.IsNullOrWhiteSpace(request.Gender) ? null : request.Gender.Trim();
        existing.DateOfBirth = request.DateOfBirth;
        existing.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        existing.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        existing.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        existing.EmergencyContactName = string.IsNullOrWhiteSpace(request.EmergencyContactName) ? null : request.EmergencyContactName.Trim();
        existing.EmergencyContactPhone = string.IsNullOrWhiteSpace(request.EmergencyContactPhone) ? null : request.EmergencyContactPhone.Trim();

        var ok = await _patientRepository.UpdateAsync(existing);
        return ok ? (true, "Patient profile updated successfully.") : (false, "Patient profile update failed.");
    }

    public async Task<(bool Success, string Message)> UpdateMyProfileAsync(UpdatePatientVM request, int callerUserId)
    {
        var patient = await _patientRepository.GetByUserIdAsync(callerUserId);
        if (patient == null) return (false, "Patient profile not found for current user.");
        return await UpdateAsync(patient.PatientId, request, callerUserId);
    }

    public async Task<(bool Success, string Message)> SetStatusAsync(long patientId, bool isActive, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Only Super Admin can change patient status.");

        var existing = await _patientRepository.GetByIdAsync(patientId);
        if (existing == null) return (false, "Patient profile not found.");

        var ok = await _patientRepository.SetStatusAsync(patientId, isActive);
        return ok ? (true, "Patient status updated successfully.") : (false, "Patient status update failed.");
    }

    private static PatientProfileVM Map(PatientModel p)
    {
        return new PatientProfileVM
        {
            PatientId = p.PatientId,
            PatientCode = p.PatientCode,
            PatientName = p.PatientName,
            Gender = p.Gender,
            DateOfBirth = p.DateOfBirth,
            Phone = p.Phone,
            Email = p.Email,
            Address = p.Address,
            EmergencyContactName = p.EmergencyContactName,
            EmergencyContactPhone = p.EmergencyContactPhone,
            IsActive = p.IsActive,
            UserId = p.UserId,
            CreatedAt = p.CreatedAt
        };
    }
}
