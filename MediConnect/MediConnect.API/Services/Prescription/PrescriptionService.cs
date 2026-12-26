using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Prescription;
using MediConnect.API.ViewModels.Prescription;
using PrescriptionModel = MediConnect.API.Models.Prescription.Prescription;
using PrescriptionDetailModel = MediConnect.API.Models.Prescription.PrescriptionDetail;

namespace MediConnect.API.Services.Prescription;

public class PrescriptionService
{
    private readonly PrescriptionRepository _repo;
    private readonly UserRoleRepository _userRoleRepository;
    public PrescriptionService(PrescriptionRepository repo, UserRoleRepository userRoleRepository)
    { _repo = repo; _userRoleRepository = userRoleRepository; }

    private static bool IsSuperAdmin(List<Role> roles) => roles.Any(r => r.IsActive && string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase));
    private static bool IsDoctor(List<Role> roles) => roles.Any(r => r.IsActive && string.Equals(r.NormalizedRoleName, "DOCTOR", StringComparison.OrdinalIgnoreCase));
    private static bool IsPatient(List<Role> roles) => roles.Any(r => r.IsActive && string.Equals(r.NormalizedRoleName, "PATIENT", StringComparison.OrdinalIgnoreCase));

    public async Task<(bool Ok, string? Error, List<PrescriptionVM>? Data)> GetAllAsync(int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        List<PrescriptionModel> list;
        if (IsSuperAdmin(roles)) list = await _repo.GetAllAsync();
        else if (IsDoctor(roles)) list = await _repo.GetAllAsync(doctorUserId: callerUserId);
        else if (IsPatient(roles)) list = await _repo.GetAllAsync(patientUserId: callerUserId);
        else return (false, "Access denied.", null);
        return (true, null, list.Select(Map).ToList());
    }

    public async Task<(bool Ok, string? Error, PrescriptionVM? Data)> GetByIdAsync(long id, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        var p = await _repo.GetByIdAsync(id);
        if (p == null) return (false, "Prescription not found.", null);
        // simple visibility: admin sees all; others must be related (we only have doctor/patient IDs here, so allow doctor/patient role users broadly for now by reusing list filter logic)
        if (!IsSuperAdmin(roles))
        {
            // allow if doctor owns or patient owns
            if (IsDoctor(roles))
            {
                var mine = await _repo.GetAllAsync(doctorUserId: callerUserId);
                if (!mine.Any(x => x.PrescriptionId == id)) return (false, "Access denied.", null);
            }
            else if (IsPatient(roles))
            {
                var mine = await _repo.GetAllAsync(patientUserId: callerUserId);
                if (!mine.Any(x => x.PrescriptionId == id)) return (false, "Access denied.", null);
            }
            else return (false, "Access denied.", null);
        }
        return (true, null, Map(p));
    }

    public async Task<(bool Ok, string? Error, long? Id)> CreateAsync(CreatePrescriptionVM vm, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles) && !IsDoctor(roles)) return (false, "Only Doctor or Super Admin can create prescriptions.", null);
        if (vm.Details == null || vm.Details.Count == 0) return (false, "At least one medicine is required.", null);
        var model = new PrescriptionModel
        {
            PrescriptionNo = $"RX-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100,999)}",
            DoctorId = vm.DoctorId,
            PatientId = vm.PatientId,
            AppointmentId = vm.AppointmentId,
            PrescriptionDate = vm.PrescriptionDate ?? DateTime.UtcNow,
            Diagnosis = string.IsNullOrWhiteSpace(vm.Diagnosis) ? null : vm.Diagnosis.Trim(),
            Advice = string.IsNullOrWhiteSpace(vm.Advice) ? null : vm.Advice.Trim(),
            FollowUpDate = vm.FollowUpDate?.Date,
            CreatedBy = callerUserId,
            Details = vm.Details.Where(d => !string.IsNullOrWhiteSpace(d.MedicineName)).Select((d, i) => new PrescriptionDetailModel
            {
                MedicineName = d.MedicineName.Trim(),
                Strength = d.Strength?.Trim(),
                Dosage = d.Dosage?.Trim(),
                Frequency = d.Frequency?.Trim(),
                Duration = d.Duration?.Trim(),
                Instructions = d.Instructions?.Trim(),
                SortOrder = d.SortOrder == 0 ? i : d.SortOrder
            }).ToList()
        };
        if (model.Details.Count == 0) return (false, "At least one medicine is required.", null);
        var id = await _repo.CreateAsync(model);
        return (true, null, id);
    }

    private static PrescriptionVM Map(PrescriptionModel p) => new()
    {
        PrescriptionId = p.PrescriptionId, PrescriptionNo = p.PrescriptionNo, DoctorId = p.DoctorId, DoctorName = p.DoctorName,
        PatientId = p.PatientId, PatientName = p.PatientName, AppointmentId = p.AppointmentId, MedicalRecordId = p.MedicalRecordId,
        PrescriptionDate = p.PrescriptionDate, Diagnosis = p.Diagnosis, Advice = p.Advice, FollowUpDate = p.FollowUpDate,
        CreatedAt = p.CreatedAt,
        Details = p.Details.Select(d => new PrescriptionDetailVM { PrescriptionDetailId = d.PrescriptionDetailId, MedicineName = d.MedicineName, Strength = d.Strength, Dosage = d.Dosage, Frequency = d.Frequency, Duration = d.Duration, Instructions = d.Instructions, SortOrder = d.SortOrder }).ToList()
    };
}
