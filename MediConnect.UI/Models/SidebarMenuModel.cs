namespace MediConnect.UI.Models;

/// <summary>
/// View model for the dynamic sidebar. It also carries the request path so the
/// Razor partial can highlight the active item without any client-side logic.
/// </summary>
public class SidebarMenuModel
{
    public bool IsAuthenticated { get; set; }

    public bool IsForbidden { get; set; }

    public string? ErrorMessage { get; set; }

    public string CurrentPath { get; set; } = "/";

    public List<UserMenuVM> Menus { get; set; } = new();

    public bool IsActive(UserMenuVM menu)
    {
        if (menu == null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(menu.MenuUrl) && UrlMatches(menu.MenuUrl))
        {
            return true;
        }

        return menu.Children.Any(IsActive);
    }

    private bool UrlMatches(string menuUrl)
    {
        var current = NormalizePath(CurrentPath);
        var target = NormalizePath(menuUrl);

        if (string.IsNullOrEmpty(target))
        {
            return false;
        }

        return string.Equals(current, target, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        var withoutQuery = path.Split('?', '#')[0];
        return withoutQuery.TrimEnd('/');
    }
}
