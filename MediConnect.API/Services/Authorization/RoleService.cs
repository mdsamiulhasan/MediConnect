using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.ViewModels.Authorization;

namespace MediConnect.API.Services.Authorization;

public class RoleService
{
    private readonly RoleRepository _roleRepository;

    public RoleService(RoleRepository roleRepository)
    {
        _roleRepository = roleRepository;
    }

    public async Task<List<RoleVM>> GetAllAsync(bool includeInactive = false)
    {
        var roles = await _roleRepository.GetAllAsync(includeInactive);
        return roles.Select(MapRole).ToList();
    }

    public async Task<RoleVM?> GetByIdAsync(int roleId)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        return role == null ? null : MapRole(role);
    }

    public async Task<(bool Success, string Message, RoleVM? Role)> CreateAsync(CreateRoleVM request)
    {
        var normalizedName = request.RoleName.Trim().ToUpperInvariant();

        var existing = await _roleRepository.GetByNormalizedNameAsync(normalizedName);
        if (existing != null)
        {
            return (false, "Role name already exists.", null);
        }

        var role = new Role
        {
            RoleName = request.RoleName.Trim(),
            NormalizedRoleName = normalizedName,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsSystemRole = false,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        var roleId = await _roleRepository.CreateAsync(role);
        role.RoleId = roleId;

        return (true, "Role created successfully.", MapRole(role));
    }

    public async Task<(bool Success, string Message)> UpdateAsync(int roleId, UpdateRoleVM request)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        if (role.IsSystemRole)
        {
            return (false, "System roles cannot be modified.");
        }

        var normalizedName = request.RoleName.Trim().ToUpperInvariant();
        var existing = await _roleRepository.GetByNormalizedNameAsync(normalizedName);
        if (existing != null && existing.RoleId != roleId)
        {
            return (false, "Role name already exists.");
        }

        role.RoleName = request.RoleName.Trim();
        role.NormalizedRoleName = normalizedName;
        role.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        role.IsActive = request.IsActive;

        var updated = await _roleRepository.UpdateAsync(role);
        return updated
            ? (true, "Role updated successfully.")
            : (false, "Role update failed.");
    }

    public async Task<(bool Success, string Message)> SetStatusAsync(int roleId, bool isActive)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        if (role.IsSystemRole && !isActive)
        {
            return (false, "System roles cannot be deactivated.");
        }

        var updated = await _roleRepository.SetStatusAsync(roleId, isActive);
        return updated
            ? (true, "Role status updated successfully.")
            : (false, "Role status update failed.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(int roleId)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        if (role.IsSystemRole)
        {
            return (false, "System roles cannot be deleted.");
        }

        var hasDependencies = await _roleRepository.HasDependenciesAsync(roleId);
        if (hasDependencies)
        {
            return (false, "Role cannot be deleted because it has related assignments.");
        }

        var deleted = await _roleRepository.DeleteAsync(roleId);
        return deleted
            ? (true, "Role deleted successfully.")
            : (false, "Role deletion failed.");
    }

    private static RoleVM MapRole(Role role)
    {
        return new RoleVM
        {
            RoleId = role.RoleId,
            RoleName = role.RoleName,
            NormalizedRoleName = role.NormalizedRoleName,
            Description = role.Description,
            IsSystemRole = role.IsSystemRole,
            IsActive = role.IsActive,
            CreatedAt = role.CreatedAt
        };
    }
}