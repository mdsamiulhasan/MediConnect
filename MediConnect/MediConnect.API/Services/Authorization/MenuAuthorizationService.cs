using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.ViewModels.Authorization;

namespace MediConnect.API.Services.Authorization;

public class MenuAuthorizationService
{
    private readonly MenuRepository _menuRepository;
    private readonly RoleMenuPermissionRepository _roleMenuPermissionRepository;

    public MenuAuthorizationService(
        MenuRepository menuRepository,
        RoleMenuPermissionRepository roleMenuPermissionRepository)
    {
        _menuRepository = menuRepository;
        _roleMenuPermissionRepository = roleMenuPermissionRepository;
    }

    /// <summary>
    /// Loads the authenticated user's menu navigation from the database.
    /// The user must be active and not deleted. A user with multiple active roles
    /// receives the union of their role and individual user menu grants; action
    /// flags are combined with logical OR. User grants are additive and cannot
    /// revoke a role grant. This preserves the existing role authorization model.
    /// </summary>
    public async Task<(bool UserIsActive, List<UserMenuVM> Menus)> GetUserMenusAsync(int userId)
    {
        if (userId <= 0)
        {
            return (false, new List<UserMenuVM>());
        }

        var userIsActive = await _roleMenuPermissionRepository.IsUserActiveAsync(userId);
        if (!userIsActive)
        {
            return (false, new List<UserMenuVM>());
        }

        var flatMenus = await _roleMenuPermissionRepository.GetUserMenusAsync(userId);
        if (flatMenus.Count == 0)
        {
            return (true, new List<UserMenuVM>());
        }

        // A child must not be exposed when an ancestor is inactive or invisible.
        var allMenus = await _menuRepository.GetAllAsync(true);
        var byId = allMenus.ToDictionary(m => m.MenuId);
        flatMenus = flatMenus
            .Where(m => HasVisibleActiveAncestors(m.MenuId, byId))
            .ToList();

        return (true, BuildTree(flatMenus));
    }

    public async Task<bool> HasMenuPermissionAsync(int userId, int menuId, string permission)
    {
        return await _roleMenuPermissionRepository.HasMenuPermissionAsync(userId, menuId, permission);
    }

    public async Task<bool> HasMenuPermissionAsync(int userId, string menuCode, string permission)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(menuCode)) return false;
        var menu = await _menuRepository.GetByCodeAsync(menuCode);
        return menu is { IsActive: true }
            && await _roleMenuPermissionRepository.HasMenuPermissionAsync(userId, menu.MenuId, permission);
    }

    public async Task<MenuPermissionSummaryVM?> GetEffectivePermissionsAsync(int userId, int menuId)
    {
        if (userId <= 0 || menuId <= 0)
        {
            return null;
        }

        return await _roleMenuPermissionRepository.GetEffectivePermissionsAsync(userId, menuId);
    }

    public async Task<MenuPermissionSummaryVM?> GetEffectivePermissionsByCodeAsync(int userId, string menuCode)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(menuCode)) return null;
        var menu = await _menuRepository.GetByCodeAsync(menuCode);
        if (menu is not { IsActive: true }) return null;
        return await _roleMenuPermissionRepository.GetEffectivePermissionsAsync(userId, menu.MenuId);
    }

    private static bool HasVisibleActiveAncestors(int menuId, Dictionary<int, Menu> byId)
    {
        var visited = new HashSet<int>();
        var currentId = menuId;

        while (byId.TryGetValue(currentId, out var current))
        {
            if (!visited.Add(currentId))
            {
                return false;
            }

            if (!current.ParentMenuId.HasValue)
            {
                return true;
            }

            if (!byId.TryGetValue(current.ParentMenuId.Value, out var parent))
            {
                // The parent is not part of the stored hierarchy. The menu will be
                // promoted to a root node by BuildTree instead of being dropped.
                return true;
            }

            if (!parent.IsActive || !parent.IsVisible)
            {
                return false;
            }

            currentId = parent.MenuId;
        }

        return false;
    }

    private static List<UserMenuVM> BuildTree(List<UserMenuVM> flatMenus)
    {
        var lookup = flatMenus
            .GroupBy(m => m.MenuId)
            .ToDictionary(g => g.Key, g => g.First());

        var roots = new List<UserMenuVM>();

        foreach (var menu in flatMenus.OrderBy(m => m.SortOrder).ThenBy(m => m.MenuName))
        {
            if (menu.ParentMenuId.HasValue && lookup.TryGetValue(menu.ParentMenuId.Value, out var parent)
                && parent.MenuId != menu.MenuId)
            {
                if (!parent.Children.Any(c => c.MenuId == menu.MenuId))
                {
                    parent.Children.Add(menu);
                }
            }
            else
            {
                roots.Add(menu);
            }
        }

        var result = new List<UserMenuVM>();
        foreach (var root in roots.OrderBy(m => m.SortOrder).ThenBy(m => m.MenuName))
        {
            if (ShouldInclude(root))
            {
                result.Add(root);
            }
        }

        return result;
    }

    /// <summary>
    /// Drops empty container menus. A parent is kept only when it has a
    /// navigable URL or at least one authorized, non-empty descendant.
    /// </summary>
    private static bool ShouldInclude(UserMenuVM menu)
    {
        if (menu.Children.Count > 0)
        {
            menu.Children = menu.Children
                .Where(ShouldInclude)
                .OrderBy(m => m.SortOrder)
                .ThenBy(m => m.MenuName)
                .ToList();

            return menu.Children.Count > 0 || !string.IsNullOrWhiteSpace(menu.MenuUrl);
        }

        return !string.IsNullOrWhiteSpace(menu.MenuUrl);
    }
}
