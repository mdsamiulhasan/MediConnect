using MediConnect.API.Services.Patient;
using MediConnect.API.ViewModels.Patient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/patients")]
[Authorize]
public class PatientsController : ControllerBase
{
    private readonly PatientService _patientService;

    public PatientsController(PatientService patientService)
    {
        _patientService = patientService;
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
            var list = await _patientService.GetAllAsync(callerId);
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
            var profile = await _patientService.GetMyProfileAsync(callerId);
            if (profile == null)
            {
                return NotFound(new { message = "Patient profile not found for current user." });
            }
            return Ok(profile);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id)
    {
        try
        {
            var callerId = GetCallerUserId();
            var profile = await _patientService.GetByIdAsync(id, callerId);
            if (profile == null)
            {
                return NotFound(new { message = "Patient profile not found." });
            }
            return Ok(profile);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePatientVM request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var callerId = GetCallerUserId();
            var result = await _patientService.CreateAsync(request, callerId);
            if (!result.Success)
            {
                if (result.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase) ||
                    result.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
                {
                    return Conflict(new { message = result.Message });
                }
                // e.g. "Only Super Admin..." => Forbidden
                if (result.Message.StartsWith("Only", StringComparison.OrdinalIgnoreCase))
                {
                    return Forbid();
                }
                return BadRequest(new { message = result.Message });
            }
            return StatusCode(StatusCodes.Status201Created, result.Data);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdatePatientVM request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var callerId = GetCallerUserId();
            var result = await _patientService.UpdateAsync(id, request, callerId);
            if (!result.Success)
            {
                if (result.Message == "Patient profile not found.")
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

    [HttpPut("my-profile")]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdatePatientVM request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var callerId = GetCallerUserId();
            var result = await _patientService.UpdateMyProfileAsync(request, callerId);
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

    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> SetStatus(long id, [FromBody] PatientStatusVM request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var callerId = GetCallerUserId();
            var result = await _patientService.SetStatusAsync(id, request.IsActive, callerId);
            if (!result.Success)
            {
                if (result.Message == "Patient profile not found.")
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
}
