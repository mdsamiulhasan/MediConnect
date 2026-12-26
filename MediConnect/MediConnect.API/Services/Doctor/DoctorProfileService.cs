using MediConnect.API.Models.Authorization;
using MediConnect.API.Models.Doctor;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Doctor;
using MediConnect.API.ViewModels.Doctor;

namespace MediConnect.API.Services.Doctor;

public class DoctorProfileService
{
    private readonly DoctorProfileRepository _doctorProfileRepository;
    private readonly UserRoleRepository _userRoleRepository;

    public DoctorProfileService(
        DoctorProfileRepository doctorProfileRepository,
        UserRoleRepository userRoleRepository)
    {
        _doctorProfileRepository = doctorProfileRepository;
        _userRoleRepository = userRoleRepository;
    }

    private static bool IsSuperAdmin(List<Role> roles)
    {
        return roles.Any(r => string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase) && r.IsActive);
    }

    private static bool IsDoctorRole(List<Role> roles)
    {
        return roles.Any(r => string.Equals(r.NormalizedRoleName, "DOCTOR", StringComparison.OrdinalIgnoreCase) && r.IsActive);
    }

    public async Task<List<DoctorProfileVM>> GetAllAsync(int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles))
        {
            throw new UnauthorizedAccessException("Only Super Admin can view all doctor profiles.");
        }

        var list = await _doctorProfileRepository.GetAllAsync();
        return list.Select(Map).ToList();
    }

    public async Task<DoctorProfileVM?> GetByIdAsync(int doctorId, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        var profile = await _doctorProfileRepository.GetByIdAsync(doctorId);
        if (profile == null) return null;

        if (IsSuperAdmin(roles))
        {
            return Map(profile);
        }

        if (IsDoctorRole(roles) && profile.UserId == callerUserId)
        {
            return Map(profile);
        }

        throw new UnauthorizedAccessException("You are not allowed to view this doctor profile.");
    }

    public async Task<DoctorProfileVM?> GetMyProfileAsync(int callerUserId)
    {
        var profile = await _doctorProfileRepository.GetByUserIdAsync(callerUserId);
        return profile == null ? null : Map(profile);
    }

    public async Task<(bool Success, string Message, DoctorProfileVM? Data)> CreateAsync(CreateDoctorProfileVM request, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles))
        {
            return (false, "Only Super Admin can create doctor profiles.", null);
        }

        var entity = new DoctorProfile
        {
            UserId = request.UserId,
            FullName = request.FullName.Trim(),
            Slug = string.IsNullOrWhiteSpace(request.Slug) ? null : request.Slug.Trim(),
            Designation = string.IsNullOrWhiteSpace(request.Designation) ? null : request.Designation.Trim(),
            PrimarySpecialty = string.IsNullOrWhiteSpace(request.PrimarySpecialty) ? null : request.PrimarySpecialty.Trim(),
            Biography = string.IsNullOrWhiteSpace(request.Biography) ? null : request.Biography.Trim(),
            ProfileImagePath = string.IsNullOrWhiteSpace(request.ProfileImagePath) ? null : request.ProfileImagePath.Trim(),
            SignatureImagePath = string.IsNullOrWhiteSpace(request.SignatureImagePath) ? null : request.SignatureImagePath.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            WebsiteUrl = string.IsNullOrWhiteSpace(request.WebsiteUrl) ? null : request.WebsiteUrl.Trim(),
            FacebookUrl = string.IsNullOrWhiteSpace(request.FacebookUrl) ? null : request.FacebookUrl.Trim(),
            LinkedInUrl = string.IsNullOrWhiteSpace(request.LinkedInUrl) ? null : request.LinkedInUrl.Trim(),
            IsActive = request.IsActive,
            IsPublic = request.IsPublic,
            ShortIntroduction = string.IsNullOrWhiteSpace(request.ShortIntroduction) ? null : request.ShortIntroduction.Trim(),
            YearsOfExperience = request.YearsOfExperience,
            AboutImagePath = string.IsNullOrWhiteSpace(request.AboutImagePath) ? null : request.AboutImagePath.Trim()
        };

        var id = await _doctorProfileRepository.CreateAsync(entity, callerUserId);
        var created = await _doctorProfileRepository.GetByIdAsync(id);
        return (true, "Doctor profile created successfully.", created == null ? null : Map(created));
    }

    public async Task<(bool Success, string Message)> UpdateAsync(int doctorId, UpdateDoctorProfileVM request, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        var existing = await _doctorProfileRepository.GetByIdAsync(doctorId);
        if (existing == null)
        {
            return (false, "Doctor profile not found.");
        }

        var isSuperAdmin = IsSuperAdmin(roles);
        var isDoctor = IsDoctorRole(roles);

        if (!isSuperAdmin)
        {
            if (!isDoctor || existing.UserId != callerUserId)
            {
                return (false, "You are not allowed to update this doctor profile.");
            }
        }

        existing.FullName = request.FullName.Trim();
        existing.Slug = string.IsNullOrWhiteSpace(request.Slug) ? null : request.Slug.Trim();
        existing.Designation = string.IsNullOrWhiteSpace(request.Designation) ? null : request.Designation.Trim();
        existing.PrimarySpecialty = string.IsNullOrWhiteSpace(request.PrimarySpecialty) ? null : request.PrimarySpecialty.Trim();
        existing.Biography = string.IsNullOrWhiteSpace(request.Biography) ? null : request.Biography.Trim();
        existing.ProfileImagePath = string.IsNullOrWhiteSpace(request.ProfileImagePath) ? null : request.ProfileImagePath.Trim();
        existing.SignatureImagePath = string.IsNullOrWhiteSpace(request.SignatureImagePath) ? null : request.SignatureImagePath.Trim();
        existing.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        existing.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        existing.WebsiteUrl = string.IsNullOrWhiteSpace(request.WebsiteUrl) ? null : request.WebsiteUrl.Trim();
        existing.FacebookUrl = string.IsNullOrWhiteSpace(request.FacebookUrl) ? null : request.FacebookUrl.Trim();
        existing.LinkedInUrl = string.IsNullOrWhiteSpace(request.LinkedInUrl) ? null : request.LinkedInUrl.Trim();
        existing.ShortIntroduction = string.IsNullOrWhiteSpace(request.ShortIntroduction) ? null : request.ShortIntroduction.Trim();
        existing.YearsOfExperience = request.YearsOfExperience;
        existing.AboutImagePath = string.IsNullOrWhiteSpace(request.AboutImagePath) ? null : request.AboutImagePath.Trim();
        // Only Super Admin can change IsActive/IsPublic via this update.
        if (isSuperAdmin)
        {
            existing.IsActive = request.IsActive;
            existing.IsPublic = request.IsPublic;
        }
        // if doctor, keep IsActive/IsPublic unchanged

        var ok = await _doctorProfileRepository.UpdateAsync(existing, callerUserId);
        return ok ? (true, "Doctor profile updated successfully.") : (false, "Doctor profile update failed.");
    }

    public async Task<(bool Success, string Message)> UpdateMyProfileAsync(UpdateDoctorProfileVM request, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsDoctorRole(roles) && !IsSuperAdmin(roles))
        {
            return (false, "Only Doctor or Super Admin can update own profile via this endpoint.");
        }

        var existing = await _doctorProfileRepository.GetByUserIdAsync(callerUserId);
        if (existing == null)
        {
            return (false, "Doctor profile not found for current user.");
        }

        // Reuse update logic but force ownership
        return await UpdateAsync(existing.DoctorId, request, callerUserId);
    }

    public async Task<(bool Success, string Message)> SetStatusAsync(int doctorId, bool isActive, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles))
        {
            return (false, "Only Super Admin can change doctor profile status.");
        }

        var existing = await _doctorProfileRepository.GetByIdAsync(doctorId);
        if (existing == null)
        {
            return (false, "Doctor profile not found.");
        }

        var ok = await _doctorProfileRepository.SetStatusAsync(doctorId, isActive, callerUserId);
        return ok ? (true, "Doctor status updated successfully.") : (false, "Doctor status update failed.");
    }

    public async Task<(bool Success, string Message)> SetPublicVisibilityAsync(int doctorId, bool isPublic, int callerUserId)
    {
        if (!await _userRoleRepository.UserExistsAsync(callerUserId))
            return (false, "Only an active Super Admin can change public Doctor visibility.");
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Only Super Admin can change public Doctor visibility.");
        var updated = await _doctorProfileRepository.SetPublicVisibilityAsync(doctorId, isPublic);
        return updated ? (true, "Public Doctor visibility updated.") : (false, "Doctor profile not found or inactive.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(int doctorId, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles))
        {
            return (false, "Only Super Admin can delete doctor profiles.");
        }

        var existing = await _doctorProfileRepository.GetByIdAsync(doctorId);
        if (existing == null)
        {
            return (false, "Doctor profile not found.");
        }

        try
        {
            var ok = await _doctorProfileRepository.DeleteAsync(doctorId);
            return ok ? (true, "Doctor profile deleted successfully.") : (false, "Doctor profile delete failed.");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547)
        {
            return (false, "Cannot delete this doctor profile because it is linked to other records (appointments/requests/etc.). Deactivate it instead.");
        }
    }

    private static DoctorProfileVM Map(DoctorProfile p)
    {
        return new DoctorProfileVM
        {
            DoctorId = p.DoctorId,
            UserId = p.UserId,
            FullName = p.FullName,
            Slug = p.Slug,
            Designation = p.Designation,
            PrimarySpecialty = p.PrimarySpecialty,
            Biography = p.Biography,
            ProfileImagePath = p.ProfileImagePath,
            SignatureImagePath = p.SignatureImagePath,
            Email = p.Email,
            Phone = p.Phone,
            WebsiteUrl = p.WebsiteUrl,
            FacebookUrl = p.FacebookUrl,
            LinkedInUrl = p.LinkedInUrl,
            IsActive = p.IsActive,
            IsPublic = p.IsPublic,
            ShortIntroduction = p.ShortIntroduction,
            YearsOfExperience = p.YearsOfExperience,
            AboutImagePath = p.AboutImagePath,
            CreatedAt = p.CreatedAt,
            ModifiedAt = p.ModifiedAt
        };
    }
}
