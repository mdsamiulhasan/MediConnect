using MediConnect.API.Filters;
using MediConnect.API.Services.Authorization;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/users/{userId:int}/roles")]
[Authorize]
public class UserRolesController : ControllerBase
{
    private readonly UserRoleService _userRoleService;

    public UserRolesController(UserRoleService userRoleService)
    {
        _userRoleService = userRoleService;
    }

    [HttpGet]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> GetRoles(int userId)
    {
        var roles = await _userRoleService.GetUserRolesAsync(userId);
        return Ok(roles);
    }

    [HttpPost]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> AssignRole(int userId, [FromBody] int roleId)
    {
        var currentUserId = GetCurrentUserId();
        var result = await _userRoleService.AssignAsync(userId, roleId, currentUserId);
        if (!result.Success)
        {
            return BadRequest(new { message = result.Message });
        }

        return StatusCode(StatusCodes.Status201Created, new { message = result.Message });
    }

    [HttpDelete("{roleId:int}")]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> RemoveRole(int userId, int roleId)
    {
        var currentUserId = GetCurrentUserId();
        var result = await _userRoleService.RemoveAsync(userId, roleId, currentUserId);
        if (!result.Success)
        {
            return result.Message.Contains("last active Super Admin", StringComparison.OrdinalIgnoreCase)
                ? Conflict(new { message = result.Message })
                : NotFound(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpPut]
    [RequirePermission("ROLES.MANAGE")]
    public async Task<IActionResult> ReplaceRoles(int userId, [FromBody] UpdateUserRolesVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var currentUserId = GetCurrentUserId();
        var result = await _userRoleService.ReplaceAsync(userId, request.RoleIds, currentUserId, currentUserId);
        if (!result.Success)
        {
            return result.Message.Contains("last active Super Admin", StringComparison.OrdinalIgnoreCase)
                ? Conflict(new { message = result.Message })
                : BadRequest(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var userId) ? userId : null;
    }
}