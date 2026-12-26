using MediConnect.API.Filters;
using MediConnect.API.Services.Authorization;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/roles")]
[Authorize]
public class RolesController : ControllerBase
{
    private readonly RoleService _roleService;
    private readonly RolePermissionService _rolePermissionService;

    public RolesController(
        RoleService roleService,
        RolePermissionService rolePermissionService)
    {
        _roleService = roleService;
        _rolePermissionService = rolePermissionService;
    }

    [HttpGet]
    [RequirePermission("ROLES.VIEW")]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
    {
        var roles = await _roleService.GetAllAsync(includeInactive);
        return Ok(roles);
    }

    [HttpGet("{id:int}")]
    [RequirePermission("ROLES.VIEW")]
    public async Task<IActionResult> GetById(int id)
    {
        var role = await _roleService.GetByIdAsync(id);
        if (role == null)
        {
            return NotFound(new { message = "Role not found." });
        }

        return Ok(role);
    }

    [HttpPost]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Create([FromBody] CreateRoleVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _roleService.CreateAsync(request);
        if (!result.Success)
        {
            return Conflict(new { message = result.Message });
        }

        return StatusCode(StatusCodes.Status201Created, result.Role);
    }

    [HttpPut("{id:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateRoleVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _roleService.UpdateAsync(id, request);
        if (!result.Success)
        {
            return result.Message == "Role not found."
                ? NotFound(new { message = result.Message })
                : Conflict(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpPatch("{id:int}/status")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] RoleStatusVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _roleService.SetStatusAsync(id, request.IsActive);
        if (!result.Success)
        {
            return result.Message == "Role not found."
                ? NotFound(new { message = result.Message })
                : BadRequest(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpDelete("{id:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _roleService.DeleteAsync(id);
        if (!result.Success)
        {
            return result.Message == "Role not found."
                ? NotFound(new { message = result.Message })
                : Conflict(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpGet("{roleId:int}/permissions")]
    [RequirePermission("ROLES.VIEW")]
    public async Task<IActionResult> GetPermissions(int roleId)
    {
        var role = await _roleService.GetByIdAsync(roleId);
        if (role == null)
        {
            return NotFound(new { message = "Role not found." });
        }

        var permissions = await _rolePermissionService.GetByRoleIdAsync(roleId);
        return Ok(permissions);
    }

    [HttpPost("{roleId:int}/permissions")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> AssignPermission(int roleId, [FromBody] AssignPermissionToRoleVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        request.RoleId = roleId;

        var result = await _rolePermissionService.AssignAsync(roleId, request, null);
        if (!result.Success)
        {
            return Conflict(new { message = result.Message });
        }

        return StatusCode(StatusCodes.Status201Created, new { message = result.Message });
    }

    [HttpPut("{roleId:int}/permissions/{permissionId:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> UpdatePermission(int roleId, int permissionId, [FromBody] bool isAllowed)
    {
        var result = await _rolePermissionService.UpdateAllowedAsync(roleId, permissionId, isAllowed);
        if (!result.Success)
        {
            return NotFound(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpDelete("{roleId:int}/permissions/{permissionId:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> RemovePermission(int roleId, int permissionId)
    {
        var result = await _rolePermissionService.RemoveAsync(roleId, permissionId);
        if (!result.Success)
        {
            return NotFound(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpPost("{roleId:int}/permissions/bulk")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> BulkAssignPermissions(int roleId, [FromBody] BulkAssignPermissionsVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _rolePermissionService.BulkAssignAsync(roleId, request, null);
        if (!result.Success)
        {
            return BadRequest(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }
}