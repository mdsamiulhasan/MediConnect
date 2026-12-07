using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.ViewModels.Authorization;

namespace MediConnect.API.Services.Authorization;

public class MenuService
{
    private readonly MenuRepository _menuRepository;

    public MenuService(MenuRepository menuRepository)
    {
        _menuRepository = menuRepository;
    }

    public async Task<List<MenuVM>> GetAllAsync(bool includeInactive = false)
    {
        var menus = await _menuRepository.GetAllAsync(true);
        return FilterHierarchy(menus, includeInactive)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.MenuName)
            .Select(MapMenu)
            .ToList();
    }

    public async Task<List<MenuTreeVM>> GetTreeAsync(bool includeInactive = false)
    {
        var menus = await _menuRepository.GetAllAsync(true);
        return BuildTree(FilterHierarchy(menus, includeInactive));
    }

    public async Task<MenuVM?> GetByIdAsync(int menuId)
    {
        var menu = await _menuRepository.GetByIdAsync(menuId);
        return menu == null ? null : MapMenu(menu);
    }

    public async Task<MenuDetailsVM?> GetDetailsAsync(int menuId)
    {
        var menu = await _menuRepository.GetByIdAsync(menuId);
        if (menu == null)
        {
            return null;
        }

        return new MenuDetailsVM
        {
            MenuId = menu.MenuId,
            ParentMenuId = menu.ParentMenuId,
            MenuName = menu.MenuName,
            MenuCode = menu.MenuCode,
            MenuUrl = menu.MenuUrl,
            Icon = menu.Icon,
            SortOrder = menu.SortOrder,
            IsVisible = menu.IsVisible,
            IsActive = menu.IsActive,
            ChildCount = await _menuRepository.CountChildrenAsync(menuId),
            RoleAssignmentCount = await _menuRepository.CountRoleAssignmentsAsync(menuId)
        };
    }

    public async Task<(bool Success, string Message, MenuVM? Menu)> CreateAsync(CreateMenuVM request)
    {
        var existing = await _menuRepository.GetByCodeAsync(request.MenuCode.Trim().ToUpperInvariant());
        if (existing != null)
        {
            return (false, "Menu code already exists.", null);
        }

        if (request.ParentMenuId.HasValue)
        {
            var parent = await _menuRepository.GetByIdAsync(request.ParentMenuId.Value);
            if (parent == null)
            {
                return (false, "Parent menu not found.", null);
            }
        }

        var menu = new Menu
        {
            ParentMenuId = request.ParentMenuId,
            MenuName = request.MenuName.Trim(),
            MenuCode = request.MenuCode.Trim().ToUpperInvariant(),
            MenuUrl = string.IsNullOrWhiteSpace(request.MenuUrl) ? null : request.MenuUrl.Trim(),
            Icon = string.IsNullOrWhiteSpace(request.Icon) ? null : request.Icon.Trim(),
            SortOrder = request.SortOrder,
            IsVisible = request.IsVisible,
            IsActive = request.IsActive
        };

        var menuId = await _menuRepository.CreateAsync(menu);
        menu.MenuId = menuId;

        return (true, "Menu created successfully.", MapMenu(menu));
    }

    public async Task<(bool Success, string Message)> UpdateAsync(int menuId, UpdateMenuVM request)
    {
        var menu = await _menuRepository.GetByIdAsync(menuId);
        if (menu == null)
        {
            return (false, "Menu not found.");
        }

        var normalizedCode = request.MenuCode.Trim().ToUpperInvariant();
        var existing = await _menuRepository.GetByCodeAsync(normalizedCode);
        if (existing != null && existing.MenuId != menuId)
        {
            return (false, "Menu code already exists.");
        }

        if (request.ParentMenuId == menuId)
        {
            return (false, "A menu cannot be its own parent.");
        }

        if (request.ParentMenuId.HasValue)
        {
            var parent = await _menuRepository.GetByIdAsync(request.ParentMenuId.Value);
            if (parent == null)
            {
                return (false, "Parent menu not found.");
            }

            var isDescendant = await _menuRepository.IsDescendantAsync(menuId, request.ParentMenuId.Value);
            if (isDescendant)
            {
                return (false, "Circular menu hierarchy is not allowed.");
            }
        }

        menu.ParentMenuId = request.ParentMenuId;
        menu.MenuName = request.MenuName.Trim();
        menu.MenuCode = normalizedCode;
        menu.MenuUrl = string.IsNullOrWhiteSpace(request.MenuUrl) ? null : request.MenuUrl.Trim();
        menu.Icon = string.IsNullOrWhiteSpace(request.Icon) ? null : request.Icon.Trim();
        menu.SortOrder = request.SortOrder;
        menu.IsVisible = request.IsVisible;
        menu.IsActive = request.IsActive;

        var updated = await _menuRepository.UpdateAsync(menu);
        return updated
            ? (true, "Menu updated successfully.")
            : (false, "Menu update failed.");
    }

    public async Task<(bool Success, string Message)> SetStatusAsync(int menuId, bool isActive)
    {
        var menu = await _menuRepository.GetByIdAsync(menuId);
        if (menu == null)
        {
            return (false, "Menu not found.");
        }

        var updated = await _menuRepository.SetStatusAsync(menuId, isActive);
        return updated
            ? (true, "Menu status updated successfully.")
            : (false, "Menu status update failed.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(int menuId)
    {
        var menu = await _menuRepository.GetByIdAsync(menuId);
        if (menu == null)
        {
            return (false, "Menu not found.");
        }

        var hasChildren = await _menuRepository.HasChildrenAsync(menuId);
        if (hasChildren)
        {
            return (false, "Menu cannot be deleted because it has child menus.");
        }

        var hasAssignments = await _menuRepository.HasRoleAssignmentsAsync(menuId);
        if (hasAssignments)
        {
            return (false, "Menu cannot be deleted because it is assigned to one or more roles.");
        }

        var deleted = await _menuRepository.DeleteAsync(menuId);
        return deleted
            ? (true, "Menu deleted successfully.")
            : (false, "Menu deletion failed.");
    }

    /// <summary>
    /// When inactive menus are excluded, children of an inactive parent must be
    /// excluded as well so that deactivating a parent never exposes active children.
    /// </summary>
    private static List<Menu> FilterHierarchy(List<Menu> allMenus, bool includeInactive)
    {
        if (includeInactive)
        {
            return allMenus;
        }

        var byId = allMenus.ToDictionary(m => m.MenuId);

        return allMenus
            .Where(m => m.IsActive && HasActiveAncestors(m, byId))
            .ToList();
    }

    private static bool HasActiveAncestors(Menu menu, Dictionary<int, Menu> byId)
    {
        var visited = new HashSet<int>();
        var current = menu;

        while (current.ParentMenuId.HasValue)
        {
            if (!visited.Add(current.MenuId))
            {
                return false;
            }

            if (!byId.TryGetValue(current.ParentMenuId.Value, out var parent))
            {
                // Orphaned menu: treat it as a root rather than hiding data silently.
                return true;
            }

            if (!parent.IsActive)
            {
                return false;
            }

            current = parent;
        }

        return true;
    }

    private static MenuVM MapMenu(Menu menu)
    {
        return new MenuVM
        {
            MenuId = menu.MenuId,
            ParentMenuId = menu.ParentMenuId,
            MenuName = menu.MenuName,
            MenuCode = menu.MenuCode,
            MenuUrl = menu.MenuUrl,
            Icon = menu.Icon,
            SortOrder = menu.SortOrder,
            IsVisible = menu.IsVisible,
            IsActive = menu.IsActive
        };
    }

    private static List<MenuTreeVM> BuildTree(List<Menu> menus)
    {
        var lookup = menus.ToDictionary(m => m.MenuId, m => new MenuTreeVM
        {
            MenuId = m.MenuId,
            ParentMenuId = m.ParentMenuId,
            MenuName = m.MenuName,
            MenuCode = m.MenuCode,
            MenuUrl = m.MenuUrl,
            Icon = m.Icon,
            SortOrder = m.SortOrder,
            IsVisible = m.IsVisible,
            IsActive = m.IsActive
        });

        var roots = new List<MenuTreeVM>();

        foreach (var menu in menus.OrderBy(m => m.SortOrder).ThenBy(m => m.MenuName))
        {
            if (menu.ParentMenuId.HasValue && lookup.ContainsKey(menu.ParentMenuId.Value))
            {
                lookup[menu.ParentMenuId.Value].Children.Add(lookup[menu.MenuId]);
            }
            else
            {
                roots.Add(lookup[menu.MenuId]);
            }
        }

        foreach (var root in roots)
        {
            SortTree(root);
        }

        return roots.OrderBy(m => m.SortOrder).ThenBy(m => m.MenuName).ToList();
    }

    private static void SortTree(MenuTreeVM node)
    {
        node.Children = node.Children.OrderBy(c => c.SortOrder).ThenBy(c => c.MenuName).ToList();
        foreach (var child in node.Children)
        {
            SortTree(child);
        }
    }
}
