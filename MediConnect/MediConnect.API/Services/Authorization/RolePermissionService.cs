using MediConnect.API.Repositories.Authorization;
using MediConnect.API.ViewModels.Authorization;

namespace MediConnect.API.Services.Authorization;

public class RolePermissionService
{
    private readonly RoleRepository _roleRepository;
    private readonly PermissionRepository _permissionRepository;
    private readonly RolePermissionRepository _rolePermissionRepository;

    public RolePermissionService(
        RoleRepository roleRepository,
        PermissionRepository permissionRepository,
        RolePermissionRepository rolePermissionRepository)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _rolePermissionRepository = rolePermissionRepository;
    }

    public async Task<List<RolePermissionDetailVM>> GetByRoleIdAsync(int roleId)
    {
        return await _rolePermissionRepository.GetByRoleIdAsync(roleId);
    }

    public async Task<(bool Success, string Message)> AssignAsync(int roleId, AssignPermissionToRoleVM request, int? grantedBy)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null || !role.IsActive)
        {
            return (false, "Role not found or inactive.");
        }

        var permission = await _permissionRepository.GetByIdAsync(request.PermissionId);
        if (permission == null || !permission.IsActive)
        {
            return (false, "Permission not found or inactive.");
        }

        var exists = await _rolePermissionRepository.ExistsAsync(roleId, request.PermissionId);
        if (exists)
        {
            return (false, "Permission is already assigned to this role.");
        }

        await _rolePermissionRepository.AssignAsync(roleId, request.PermissionId, request.IsAllowed, grantedBy);
        return (true, "Permission assigned successfully.");
    }

    public async Task<(bool Success, string Message)> UpdateAllowedAsync(int roleId, int permissionId, bool isAllowed)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        var permission = await _permissionRepository.GetByIdAsync(permissionId);
        if (permission == null)
        {
            return (false, "Permission not found.");
        }

        var updated = await _rolePermissionRepository.UpdateAllowedAsync(roleId, permissionId, isAllowed);
        return updated
            ? (true, "Permission assignment updated successfully.")
            : (false, "Permission assignment not found.");
    }

    public async Task<(bool Success, string Message)> RemoveAsync(int roleId, int permissionId)
    {
        var removed = await _rolePermissionRepository.RemoveAsync(roleId, permissionId);
        return removed
            ? (true, "Permission assignment removed successfully.")
            : (false, "Permission assignment not found.");
    }

    public async Task<(bool Success, string Message)> BulkAssignAsync(int roleId, BulkAssignPermissionsVM request, int? grantedBy)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null || !role.IsActive)
        {
            return (false, "Role not found or inactive.");
        }

        foreach (var permissionId in request.PermissionIds)
        {
            var permission = await _permissionRepository.GetByIdAsync(permissionId);
            if (permission == null || !permission.IsActive)
            {
                return (false, $"Permission {permissionId} not found or inactive.");
            }
        }

        await _rolePermissionRepository.BulkAssignAsync(roleId, request.PermissionIds, request.IsAllowed, grantedBy);
        return (true, "Permissions assigned successfully.");
    }
}