using MediConnect.UI.Services;
using MediConnect.UI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MediConnect.UI.Filters;

public sealed class MenuPagePermissionFilter : IAsyncAuthorizationFilter
{
    private readonly UserSessionService _session;
    private readonly MenuApiClient _menus;
    public MenuPagePermissionFilter(UserSessionService session, MenuApiClient menus) { _session=session; _menus=menus; }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (!_session.IsAuthenticated || _session.IsSuperAdmin) return;
        var path = context.HttpContext.Request.Path.Value?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(path)) return;
        var result = await _menus.GetMyMenusAsync(_session.GetAccessToken(), context.HttpContext.RequestAborted);
        if (!result.IsSuccess) { context.Result = new StatusCodeResult(StatusCodes.Status503ServiceUnavailable); return; }
        var all = Flatten(result.Menus);
        var normalizedPath = Normalize(path);
        // Menu routes commonly have detail/action segments (for example /Users/Edit/4).
        // Treat the configured menu URL as the protected route prefix.
        var matching = all.Where(m =>
        {
            var route = Normalize(m.MenuUrl);
            return route.Length > 0 && (normalizedPath == route || normalizedPath.StartsWith(route + "/", StringComparison.OrdinalIgnoreCase));
        }).ToList();
        if (matching.Count > 0 && matching.All(m => !m.CanView)) context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
    }

    private static IEnumerable<UserMenuVM> Flatten(IEnumerable<UserMenuVM> menus)
    {
        foreach (var menu in menus) { yield return menu; foreach (var child in Flatten(menu.Children)) yield return child; }
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var path = value.Split('?', 2)[0].Trim().TrimEnd('/');
        return path.StartsWith('/') ? path : "/" + path;
    }
}
