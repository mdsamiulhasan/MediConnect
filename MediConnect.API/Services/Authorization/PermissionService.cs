using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.ViewModels.Authorization;

namespace MediConnect.API.Services.Authorization;

public class PermissionService
{
    private readonly PermissionRepository _permissionRepository;

    public PermissionService(PermissionRepository permissionRepository)
    {
        _permissionRepository = permissionRepository;
    }

    public async Task<List<PermissionVM>> GetAllAsync(bool includeInactive = false)
    {
        var permissions = await _permissionRepository.GetAllAsync(includeInactive);
        return permissions.Select(MapPermission).ToList();
    }

    public async Task<PermissionVM?> GetByIdAsync(int permissionId)
    {
        var permission = await _permissionRepository.GetByIdAsync(permissionId);
        return permission == null ? null : MapPermission(permission);
    }

    public async Task<(bool Success, string Message, PermissionVM? Permission)> CreateAsync(Permission permission)
    {
        var existing = await _permissionRepository.GetByCodeAsync(permission.PermissionCode);
        if (existing != null)
        {
            return (false, "Permission code already exists.", null);
        }

        var permissionId = await _permissionRepository.CreateAsync(permission);
        permission.PermissionId = permissionId;

        return (true, "Permission created successfully.", MapPermission(permission));
    }

    public async Task<(bool Success, string Message)> UpdateAsync(Permission permission)
    {
        var existing = await _permissionRepository.GetByIdAsync(permission.PermissionId);
        if (existing == null)
        {
            return (false, "Permission not found.");
        }

        var codeOwner = await _permissionRepository.GetByCodeAsync(permission.PermissionCode);
        if (codeOwner != null && codeOwner.PermissionId != permission.PermissionId)
        {
            return (false, "Permission code already exists.");
        }

        var updated = await _permissionRepository.UpdateAsync(permission);
        return updated
            ? (true, "Permission updated successfully.")
            : (false, "Permission update failed.");
    }

    public async Task<(bool Success, string Message)> SetStatusAsync(int permissionId, bool isActive)
    {
        var permission = await _permissionRepository.GetByIdAsync(permissionId);
        if (permission == null)
        {
            return (false, "Permission not found.");
        }

        var updated = await _permissionRepository.SetStatusAsync(permissionId, isActive);
        return updated
            ? (true, "Permission status updated successfully.")
            : (false, "Permission status update failed.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(int permissionId)
    {
        var permission = await _permissionRepository.GetByIdAsync(permissionId);
        if (permission == null)
        {
            return (false, "Permission not found.");
        }

        var isAssigned = await _permissionRepository.IsAssignedToRoleAsync(permissionId);
        if (isAssigned)
        {
            return (false, "Permission cannot be deleted because it is assigned to one or more roles.");
        }

        var deleted = await _permissionRepository.DeleteAsync(permissionId);
        return deleted
            ? (true, "Permission deleted successfully.")
            : (false, "Permission deletion failed.");
    }

    private static PermissionVM MapPermission(Permission permission)
    {
        return new PermissionVM
        {
            PermissionId = permission.PermissionId,
            PermissionName = permission.PermissionName,
            PermissionCode = permission.PermissionCode,
            ModuleName = permission.ModuleName,
            Description = permission.Description,
            IsActive = permission.IsActive
        };
    }
}