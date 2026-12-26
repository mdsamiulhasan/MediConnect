using MediConnect.API.Services.Doctor;
using MediConnect.API.ViewModels.Doctor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using MediConnect.API.Filters;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/doctors")]
[Authorize]
public class DoctorsController : ControllerBase
{
    private readonly DoctorProfileService _doctorProfileService;
    private readonly ILogger<DoctorsController> _logger;

    public DoctorsController(DoctorProfileService doctorProfileService, ILogger<DoctorsController> logger)
    {
        _doctorProfileService = doctorProfileService;
        _logger = logger;
    }

    private int GetCallerUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId) || userId <= 0)
        {
            throw new UnauthorizedAccessException("Invalid user context.");
        }
        return userId;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        try
        {
            var callerId = GetCallerUserId();
            var list = await _doctorProfileService.GetAllAsync(callerId);
            return Ok(list);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpGet("my-profile")]
    public async Task<IActionResult> GetMyProfile()
    {
        try
        {
            var callerId = GetCallerUserId();
            var profile = await _doctorProfileService.GetMyProfileAsync(callerId);
            if (profile == null)
            {
                return NotFound(new { message = "Doctor profile not found for current user." });
            }
            return Ok(profile);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        try
        {
            var callerId = GetCallerUserId();
            var profile = await _doctorProfileService.GetByIdAsync(id, callerId);
            if (profile == null)
            {
                return NotFound(new { message = "Doctor profile not found." });
            }
            return Ok(profile);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateDoctorProfileVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var callerId = GetCallerUserId();
            var result = await _doctorProfileService.CreateAsync(request, callerId);
            if (!result.Success)
            {
                return result.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase)
                    ? Conflict(new { message = result.Message })
                    : Forbid();
            }
            return StatusCode(StatusCodes.Status201Created, result.Data);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
        {
            var msg = ex.Message.Contains("FullName", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("Name", StringComparison.OrdinalIgnoreCase)
                ? "A doctor profile with this name already exists. Please use a different name."
                : "A doctor profile with the same unique value already exists.";
            return Conflict(new { message = msg });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error creating doctor profile");
            return StatusCode(500, new { message = "A database error occurred." });
        }
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateDoctorProfileVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var callerId = GetCallerUserId();
            var result = await _doctorProfileService.UpdateAsync(id, request, callerId);
            if (!result.Success)
            {
                if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
                {
                    return NotFound(new { message = result.Message });
                }
                if (result.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
                {
                    return Conflict(new { message = result.Message });
                }
                if (result.Message.Contains("not allowed", StringComparison.OrdinalIgnoreCase) ||
                    result.Message.Contains("Only Super Admin", StringComparison.OrdinalIgnoreCase))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = result.Message });
                }
                return BadRequest(new { message = result.Message });
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
        {
            var msg = ex.Message.Contains("FullName", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("Name", StringComparison.OrdinalIgnoreCase)
                ? "A doctor profile with this name already exists. Please use a different name."
                : "A doctor profile with the same unique value already exists.";
            return Conflict(new { message = msg });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error updating doctor profile {DoctorId}", id);
            return StatusCode(500, new { message = "A database error occurred." });
        }
    }

    [HttpPut("my-profile")]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateDoctorProfileVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var callerId = GetCallerUserId();
            var result = await _doctorProfileService.UpdateMyProfileAsync(request, callerId);
            if (!result.Success)
            {
                if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
                {
                    return NotFound(new { message = result.Message });
                }
                return Forbid();
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] DoctorStatusVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var callerId = GetCallerUserId();
            var result = await _doctorProfileService.SetStatusAsync(id, request.IsActive, callerId);
            if (!result.Success)
            {
                if (result.Message == "Doctor profile not found.")
                {
                    return NotFound(new { message = result.Message });
                }
                return Forbid();
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid doctor id." });
        try
        {
            var callerId = GetCallerUserId();
            var result = await _doctorProfileService.DeleteAsync(id, callerId);
            if (!result.Success)
            {
                if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
                    return NotFound(new { message = result.Message });
                if (result.Message.Contains("Only Super Admin", StringComparison.OrdinalIgnoreCase))
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = result.Message });
                return BadRequest(new { message = result.Message });
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error deleting doctor {DoctorId}", id);
            return StatusCode(500, new { message = "A database error occurred." });
        }
    }

    [HttpPatch("{id:int}/public-visibility")]
    [RequirePermission("DOCTOR.MANAGE")]
    [RequireMenuPermission("EDIT", "DOCTOR")]
    public async Task<IActionResult> SetPublicVisibility(int id, [FromBody] DoctorVisibilityVM request)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var callerId = GetCallerUserId();
            if (!request.IsPublic.HasValue) return BadRequest(new { message = "IsPublic is required." });
            var result = await _doctorProfileService.SetPublicVisibilityAsync(id, request.IsPublic.Value, callerId);
            if (!result.Success)
                return result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)
                    ? NotFound(new { message = result.Message })
                    : Forbid();
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (SqlException ex) when (ex.Number == 207)
        {
            _logger.LogWarning("Doctor public-visibility schema is not installed (SQL error {SqlErrorNumber}).", ex.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Public visibility settings are not configured." });
        }
    }
}
