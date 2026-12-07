using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.ViewModels.Authorization;

namespace MediConnect.API.Services.Authorization;

public class RoleMenuPermissionService
{
    private const string SuperAdminNormalizedName = "SUPERADMIN";

    private readonly RoleRepository _roleRepository;
    private readonly MenuRepository _menuRepository;
    private readonly RoleMenuPermissionRepository _roleMenuPermissionRepository;

    public RoleMenuPermissionService(
        RoleRepository roleRepository,
        MenuRepository menuRepository,
        RoleMenuPermissionRepository roleMenuPermissionRepository)
    {
        _roleRepository = roleRepository;
        _menuRepository = menuRepository;
        _roleMenuPermissionRepository = roleMenuPermissionRepository;
    }

    public async Task<List<RoleMenuPermissionVM>?> GetByRoleIdAsync(int roleId)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return null;
        }

        return await _roleMenuPermissionRepository.GetByRoleIdAsync(roleId);
    }

    public async Task<(bool Success, string Message)> AssignAsync(int roleId, AssignMenuPermissionVM request)
    {
        if (!request.MenuId.HasValue || request.MenuId.Value <= 0)
        {
            return (false, "Menu id is required.");
        }

        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        if (!role.IsActive)
        {
            return (false, "Role is inactive.");
        }

        var menuId = request.MenuId.Value;
        var menu = await _menuRepository.GetByIdAsync(menuId);
        if (menu == null)
        {
            return (false, "Menu not found.");
        }

        if (!menu.IsActive)
        {
            return (false, "Menu is inactive.");
        }

        var exists = await _roleMenuPermissionRepository.ExistsAsync(roleId, menuId);
        if (exists)
        {
            return (false, "Menu is already assigned to this role.");
        }

        var isSuperAdmin = IsSuperAdmin(role);

        await _roleMenuPermissionRepository.AssignAsync(
            roleId,
            menuId,
            isSuperAdmin || request.CanView,
            isSuperAdmin || request.CanAdd,
            isSuperAdmin || request.CanEdit,
            isSuperAdmin || request.CanDelete,
            isSuperAdmin || request.CanExport);

        return (true, "Menu permission assigned successfully.");
    }

    public async Task<(bool Success, string Message)> UpdateAsync(int roleId, int menuId, AssignMenuPermissionVM request)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        if (!role.IsActive)
        {
            return (false, "Role is inactive.");
        }

        var menu = await _menuRepository.GetByIdAsync(menuId);
        if (menu == null)
        {
            return (false, "Menu not found.");
        }

        if (!menu.IsActive)
        {
            return (false, "Menu is inactive.");
        }

        if (IsSuperAdmin(role)
            && !(request.CanView && request.CanAdd && request.CanEdit && request.CanDelete && request.CanExport))
        {
            return (false, "Super Admin menu permissions cannot be reduced.");
        }

        var updated = await _roleMenuPermissionRepository.UpdateAsync(
            roleId,
            menuId,
            request.CanView,
            request.CanAdd,
            request.CanEdit,
            request.CanDelete,
            request.CanExport);

        return updated
            ? (true, "Menu permission updated successfully.")
            : (false, "Menu permission assignment not found.");
    }

    public async Task<(bool Success, string Message)> RemoveAsync(int roleId, int menuId)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        if (IsSuperAdmin(role))
        {
            return (false, "Super Admin menu permissions cannot be removed.");
        }

        var menu = await _menuRepository.GetByIdAsync(menuId);
        if (menu == null)
        {
            return (false, "Menu not found.");
        }

        var removed = await _roleMenuPermissionRepository.RemoveAsync(roleId, menuId);
        return removed
            ? (true, "Menu permission removed successfully.")
            : (false, "Menu permission assignment not found.");
    }

    public async Task<(bool Success, string Message)> BulkAssignAsync(int roleId, BulkAssignMenuPermissionsVM request)
    {
        if (request.MenuIds == null || request.MenuIds.Count == 0)
        {
            return (false, "At least one menu id is required.");
        }

        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        if (!role.IsActive)
        {
            return (false, "Role is inactive.");
        }

        var menuIds = request.MenuIds.Distinct().ToList();
        foreach (var menuId in menuIds)
        {
            if (menuId <= 0)
            {
                return (false, "Menu id must be a positive integer.");
            }

            var menu = await _menuRepository.GetByIdAsync(menuId);
            if (menu == null)
            {
                return (false, $"Menu {menuId} not found.");
            }

            if (!menu.IsActive)
            {
                return (false, $"Menu {menuId} is inactive.");
            }
        }

        var isSuperAdmin = IsSuperAdmin(role);

        await _roleMenuPermissionRepository.BulkAssignAsync(
            roleId,
            menuIds,
            isSuperAdmin || request.CanView,
            isSuperAdmin || request.CanAdd,
            isSuperAdmin || request.CanEdit,
            isSuperAdmin || request.CanDelete,
            isSuperAdmin || request.CanExport);

        return (true, "Menu permissions assigned successfully.");
    }

    private static bool IsSuperAdmin(Role role)
    {
        return string.Equals(role.NormalizedRoleName, SuperAdminNormalizedName, StringComparison.OrdinalIgnoreCase);
    }
}
