using MediConnect.API.Filters;
using MediConnect.API.Models.Authorization;
using MediConnect.API.Services.Authorization;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/permissions")]
[Authorize]
public class PermissionsController : ControllerBase
{
    private readonly PermissionService _permissionService;

    public PermissionsController(PermissionService permissionService)
    {
        _permissionService = permissionService;
    }

    [HttpGet]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
    {
        var permissions = await _permissionService.GetAllAsync(includeInactive);
        return Ok(permissions);
    }

    [HttpGet("{id:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> GetById(int id)
    {
        var permission = await _permissionService.GetByIdAsync(id);
        if (permission == null)
        {
            return NotFound(new { message = "Permission not found." });
        }

        return Ok(permission);
    }

    [HttpPost]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Create([FromBody] PermissionVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var permission = new Permission
        {
            PermissionName = request.PermissionName.Trim(),
            PermissionCode = request.PermissionCode.Trim().ToUpperInvariant(),
            ModuleName = request.ModuleName.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsActive = request.IsActive
        };

        var result = await _permissionService.CreateAsync(permission);
        if (!result.Success)
        {
            return Conflict(new { message = result.Message });
        }

        return StatusCode(StatusCodes.Status201Created, result.Permission);
    }

    [HttpPut("{id:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Update(int id, [FromBody] PermissionVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var permission = new Permission
        {
            PermissionId = id,
            PermissionName = request.PermissionName.Trim(),
            PermissionCode = request.PermissionCode.Trim().ToUpperInvariant(),
            ModuleName = request.ModuleName.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsActive = request.IsActive
        };

        var result = await _permissionService.UpdateAsync(permission);
        if (!result.Success)
        {
            return result.Message == "Permission not found."
                ? NotFound(new { message = result.Message })
                : Conflict(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpPatch("{id:int}/status")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] PermissionStatusVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var result = await _permissionService.SetStatusAsync(id, request.IsActive);
        if (!result.Success)
        {
            return NotFound(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpDelete("{id:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _permissionService.DeleteAsync(id);
        if (!result.Success)
        {
            return result.Message == "Permission not found."
                ? NotFound(new { message = result.Message })
                : Conflict(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }
}