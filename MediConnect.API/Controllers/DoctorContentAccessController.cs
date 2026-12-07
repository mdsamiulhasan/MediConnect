using System.Security.Claims;
using MediConnect.API.Services.Content;
using MediConnect.API.ViewModels.Content;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using MediConnect.API.Filters;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/doctor-contents/{contentId:long}/access")]
[Authorize]
public sealed class DoctorContentAccessController : ControllerBase
{
    private readonly DoctorContentService _contentService;

    public DoctorContentAccessController(DoctorContentService contentService)
    {
        _contentService = contentService;
    }

    private int? CallerUserId
    {
        get
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(value, out var id) && id > 0 ? id : null;
        }
    }

    [HttpGet]
    [RequireMenuPermission("EDIT", "CONTENT")]
    public async Task<IActionResult> Get(long contentId)
    {
        if (!CallerUserId.HasValue) return Unauthorized();
        try
        {
            var settings = await _contentService.GetContentAccessAsync(contentId, CallerUserId.Value);
            return settings == null ? NotFound() : Ok(settings);
        }
        catch (ContentAccessNotFoundException) { return NotFound(); }
        catch (SqlException ex) { return MapDatabaseError(ex); }
    }

    [HttpPut]
    [RequireMenuPermission("EDIT", "CONTENT")]
    public async Task<IActionResult> Update(long contentId, [FromBody] UpdateContentAccessVM request)
    {
        if (!CallerUserId.HasValue) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var updated = await _contentService.UpdateContentVisibilityAsync(
                contentId, CallerUserId.Value, request.Visibility, request.RowVersion);
            return updated
                ? Ok(new { message = "Content visibility updated." })
                : Conflict(new { message = "Content was changed by another request. Reload and try again." });
        }
        catch (ContentAccessNotFoundException) { return NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (SqlException ex) { return MapDatabaseError(ex); }
    }

    [HttpGet("users")]
    [RequireMenuPermission("EDIT", "CONTENT")]
    public async Task<IActionResult> GetUsers(long contentId, [FromQuery] string? search)
    {
        if (!CallerUserId.HasValue) return Unauthorized();
        try
        {
            return Ok(await _contentService.SearchContentAccessUsersAsync(contentId, CallerUserId.Value, search));
        }
        catch (ContentAccessNotFoundException) { return NotFound(); }
        catch (SqlException ex) { return MapDatabaseError(ex); }
    }

    [HttpPost("users")]
    [RequireMenuPermission("ADD", "CONTENT")]
    public async Task<IActionResult> AddUsers(long contentId, [FromBody] ContentAccessUserIdsVM request)
    {
        if (!CallerUserId.HasValue) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            await _contentService.AddContentAccessUsersAsync(contentId, CallerUserId.Value, request.UserIds);
            return StatusCode(StatusCodes.Status201Created, new { message = "User access granted." });
        }
        catch (ContentAccessNotFoundException) { return NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        catch (SqlException ex) { return MapDatabaseError(ex); }
    }

    [HttpDelete("users/{userId:int}")]
    [RequireMenuPermission("DELETE", "CONTENT")]
    public async Task<IActionResult> RemoveUser(long contentId, int userId)
    {
        if (!CallerUserId.HasValue) return Unauthorized();
        try
        {
            var removed = await _contentService.RemoveContentAccessUserAsync(contentId, CallerUserId.Value, userId);
            return removed ? NoContent() : NotFound();
        }
        catch (ContentAccessNotFoundException) { return NotFound(); }
        catch (SqlException ex) { return MapDatabaseError(ex); }
    }

    [HttpGet("roles")]
    [RequireMenuPermission("EDIT", "CONTENT")]
    public async Task<IActionResult> GetRoles(long contentId)
    {
        if (!CallerUserId.HasValue) return Unauthorized();
        try
        {
            return Ok(await _contentService.GetContentAccessRolesAsync(contentId, CallerUserId.Value));
        }
        catch (ContentAccessNotFoundException) { return NotFound(); }
        catch (SqlException ex) { return MapDatabaseError(ex); }
    }

    [HttpPost("roles")]
    [RequireMenuPermission("ADD", "CONTENT")]
    public async Task<IActionResult> AddRoles(long contentId, [FromBody] ContentAccessRoleIdsVM request)
    {
        if (!CallerUserId.HasValue) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            await _contentService.AddContentAccessRolesAsync(contentId, CallerUserId.Value, request.RoleIds);
            return StatusCode(StatusCodes.Status201Created, new { message = "Role access granted." });
        }
        catch (ContentAccessNotFoundException) { return NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        catch (SqlException ex) { return MapDatabaseError(ex); }
    }

    [HttpDelete("roles/{roleId:int}")]
    [RequireMenuPermission("DELETE", "CONTENT")]
    public async Task<IActionResult> RemoveRole(long contentId, int roleId)
    {
        if (!CallerUserId.HasValue) return Unauthorized();
        try
        {
            var removed = await _contentService.RemoveContentAccessRoleAsync(contentId, CallerUserId.Value, roleId);
            return removed ? NoContent() : NotFound();
        }
        catch (ContentAccessNotFoundException) { return NotFound(); }
        catch (SqlException ex) { return MapDatabaseError(ex); }
    }

    private IActionResult MapDatabaseError(SqlException exception)
    {
        if (exception.Errors.Cast<SqlError>().Any(error => error.Number is 2601 or 2627))
            return Conflict(new { message = "The access assignment already exists." });
        if (exception.Errors.Cast<SqlError>().Any(error => error.Number == 547))
            return BadRequest(new { message = "The access assignment references invalid data." });
        return StatusCode(StatusCodes.Status500InternalServerError,
            new { message = "An unexpected server error occurred." });
    }
}
