using MediConnect.API.Services.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace MediConnect.API.Filters;

/// <summary>
/// Enforces menu-level action permissions stored in dbo.RoleMenuPermissions.
/// Use this for business/module endpoints that are represented by a menu
/// (for example a Doctors controller protected by the DOCTOR menu).
///
/// Phase 04's <see cref="RequirePermissionAttribute"/> remains the correct
/// mechanism for application/module permission codes (for example
/// ROLES.MANAGE or MENUS.VIEW). Do not replace one model with the other.
///
/// Supply a menu code for module routes, or use a route parameter named
/// "menuId" or "id" for menu-specific routes.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class RequireMenuPermissionAttribute : Attribute, IAsyncAuthorizationFilter
{
    private readonly string _permission;
    private readonly string? _menuCode;

    public RequireMenuPermissionAttribute(string permission)
    {
        _permission = permission;
    }

    public RequireMenuPermissionAttribute(string permission, string menuCode)
    {
        _permission = permission;
        _menuCode = menuCode;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;

        if (user?.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        // Super Admin is an explicit global bypass, independent of menu seed rows.
        if (user.IsInRole("SuperAdmin") || user.IsInRole("SUPERADMIN")) return;

        var userIdClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId) || userId <= 0)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        if (string.IsNullOrWhiteSpace(_permission))
        {
            context.Result = new ForbidResult();
            return;
        }

        var menuAuthorizationService = context.HttpContext.RequestServices
            .GetRequiredService<MenuAuthorizationService>();
        bool hasPermission;
        if (!string.IsNullOrWhiteSpace(_menuCode))
        {
            hasPermission = await menuAuthorizationService.HasMenuPermissionAsync(userId, _menuCode, _permission);
        }
        else
        {
        if (!context.RouteData.Values.TryGetValue("menuId", out var menuIdValue)
            && !context.RouteData.Values.TryGetValue("id", out menuIdValue))
        {
            context.Result = new BadRequestObjectResult(new { message = "Menu id is required." });
            return;
        }

        if (!int.TryParse(menuIdValue?.ToString(), out var menuId) || menuId <= 0)
        {
            context.Result = new BadRequestObjectResult(new { message = "Invalid menu id." });
            return;
        }

        hasPermission = await menuAuthorizationService.HasMenuPermissionAsync(userId, menuId, _permission);
        }
        if (!hasPermission)
        {
            context.Result = new ForbidResult();
        }
    }
}
