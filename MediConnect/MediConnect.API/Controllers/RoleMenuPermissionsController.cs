using MediConnect.API.Filters;
using MediConnect.API.Services.Authorization;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/roles/{roleId:int}/menus")]
[Authorize]
public class RoleMenuPermissionsController : ControllerBase
{
    private readonly RoleMenuPermissionService _roleMenuPermissionService;

    public RoleMenuPermissionsController(RoleMenuPermissionService roleMenuPermissionService)
    {
        _roleMenuPermissionService = roleMenuPermissionService;
    }

    [HttpGet]
    [RequirePermission("ROLES.VIEW")]
    public async Task<IActionResult> GetByRole(int roleId)
    {
        var permissions = await _roleMenuPermissionService.GetByRoleIdAsync(roleId);
        if (permissions == null)
        {
            return NotFound(new { message = "Role not found." });
        }

        return Ok(permissions);
    }

    [HttpPost]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Assign(int roleId, [FromBody] AssignMenuPermissionVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        if (!request.MenuId.HasValue || request.MenuId.Value <= 0)
        {
            return BadRequest(new { message = "Menu id is required." });
        }

        var result = await _roleMenuPermissionService.AssignAsync(roleId, request);
        if (!result.Success)
        {
            return RoleMenuError(result.Message);
        }

        return StatusCode(StatusCodes.Status201Created, new { message = result.Message });
    }

    [HttpPut("{menuId:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Update(int roleId, int menuId, [FromBody] AssignMenuPermissionVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        request.MenuId = menuId;

        var result = await _roleMenuPermissionService.UpdateAsync(roleId, menuId, request);
        if (!result.Success)
        {
            return RoleMenuError(result.Message);
        }

        return Ok(new { message = result.Message });
    }

    [HttpDelete("{menuId:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Remove(int roleId, int menuId)
    {
        var result = await _roleMenuPermissionService.RemoveAsync(roleId, menuId);
        if (!result.Success)
        {
            return RoleMenuError(result.Message);
        }

        return Ok(new { message = result.Message });
    }

    [HttpPost("bulk")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> BulkAssign(int roleId, [FromBody] BulkAssignMenuPermissionsVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _roleMenuPermissionService.BulkAssignAsync(roleId, request);
        if (!result.Success)
        {
            return RoleMenuError(result.Message);
        }

        return Ok(new { message = result.Message });
    }

    private IActionResult RoleMenuError(string message)
    {
        if (message is "Role not found." or "Menu not found." or "Menu permission assignment not found.")
        {
            return NotFound(new { message });
        }

        if (message is "Role is inactive."
            or "Menu is inactive."
            or "Menu is already assigned to this role."
            or "Super Admin menu permissions cannot be removed."
            or "Super Admin menu permissions cannot be reduced.")
        {
            return Conflict(new { message });
        }

        return BadRequest(new { message });
    }
}
