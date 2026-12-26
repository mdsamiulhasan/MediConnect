using MediConnect.API.Filters;
using MediConnect.API.Services.Authorization;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/menus")]
[Authorize]
public class MenusController : ControllerBase
{
    private readonly MenuService _menuService;
    private readonly MenuAuthorizationService _menuAuthorizationService;

    public MenusController(
        MenuService menuService,
        MenuAuthorizationService menuAuthorizationService)
    {
        _menuService = menuService;
        _menuAuthorizationService = menuAuthorizationService;
    }

    [HttpGet]
    [RequirePermission("MENUS.VIEW")]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
    {
        var menus = await _menuService.GetAllAsync(includeInactive);
        return Ok(menus);
    }

    [HttpGet("tree")]
    [RequirePermission("MENUS.VIEW")]
    public async Task<IActionResult> GetTree([FromQuery] bool includeInactive = false)
    {
        var menus = await _menuService.GetTreeAsync(includeInactive);
        return Ok(menus);
    }

    /// <summary>
    /// Returns the sidebar navigation for the authenticated user. The user id is
    /// always taken from the validated JWT; the client cannot supply it.
    /// </summary>
    [HttpGet("my")]
    public async Task<IActionResult> GetMyMenus()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId) || userId <= 0)
        {
            return Unauthorized();
        }

        var result = await _menuAuthorizationService.GetUserMenusAsync(userId);
        if (!result.UserIsActive)
        {
            return Forbid();
        }

        return Ok(result.Menus);
    }

    /// <summary>
    /// Returns the caller's effective action permissions for one menu. This is
    /// the menu-level (RoleMenuPermissions) authorization model, not the Phase 04
    /// permission-code model used by menu management endpoints.
    /// </summary>
    [HttpGet("{menuId:int}/permissions/me")]
    public async Task<IActionResult> GetMyMenuPermissions(int menuId)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId) || userId <= 0)
        {
            return Unauthorized();
        }

        var permissions = await _menuAuthorizationService.GetEffectivePermissionsAsync(userId, menuId);
        if (permissions == null)
        {
            return Forbid();
        }

        return Ok(permissions);
    }

    /// <summary>Returns only the caller's effective grants for a menu code.</summary>
    [HttpGet("code/{menuCode}/permissions/me")]
    public async Task<IActionResult> GetMyMenuPermissionsByCode(string menuCode)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId) || userId <= 0) return Unauthorized();
        var permissions = await _menuAuthorizationService.GetEffectivePermissionsByCodeAsync(userId, menuCode);
        return permissions == null ? Forbid() : Ok(permissions);
    }

    [HttpGet("{id:int}")]
    [RequirePermission("MENUS.VIEW")]
    public async Task<IActionResult> GetById(int id)
    {
        var menu = await _menuService.GetDetailsAsync(id);
        if (menu == null)
        {
            return NotFound(new { message = "Menu not found." });
        }

        return Ok(menu);
    }

    [HttpPost]
    [RequirePermission("MENUS.MANAGE")]
    public async Task<IActionResult> Create([FromBody] CreateMenuVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _menuService.CreateAsync(request);
        if (!result.Success)
        {
            return MenuError(result.Message);
        }

        return StatusCode(StatusCodes.Status201Created, result.Menu);
    }

    [HttpPut("{id:int}")]
    [RequirePermission("MENUS.MANAGE")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateMenuVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _menuService.UpdateAsync(id, request);
        if (!result.Success)
        {
            return MenuError(result.Message);
        }

        return Ok(new { message = result.Message });
    }

    [HttpPatch("{id:int}/status")]
    [RequirePermission("MENUS.MANAGE")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] MenuStatusVM request)
    {
        if (!ModelState.IsValid || !request.IsActive.HasValue)
        {
            return BadRequest(ModelState);
        }

        var result = await _menuService.SetStatusAsync(id, request.IsActive.Value);
        if (!result.Success)
        {
            return MenuError(result.Message);
        }

        return Ok(new { message = result.Message });
    }

    [HttpDelete("{id:int}")]
    [RequirePermission("MENUS.MANAGE")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _menuService.DeleteAsync(id);
        if (!result.Success)
        {
            return MenuError(result.Message);
        }

        return Ok(new { message = result.Message });
    }

    private IActionResult MenuError(string message)
    {
        if (message == "Menu not found.")
        {
            return NotFound(new { message });
        }

        if (message is "Parent menu not found."
            or "A menu cannot be its own parent."
            or "Circular menu hierarchy is not allowed.")
        {
            return BadRequest(new { message });
        }

        if (message is "Menu code already exists."
            or "Menu cannot be deleted because it has child menus."
            or "Menu cannot be deleted because it is assigned to one or more roles.")
        {
            return Conflict(new { message });
        }

        return StatusCode(StatusCodes.Status500InternalServerError, new { message });
    }
}
