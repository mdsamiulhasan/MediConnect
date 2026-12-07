using MediConnect.API.Services.Appointment;
using MediConnect.API.ViewModels.Appointment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/appointments")]
[Authorize]
public class AppointmentsController : ControllerBase
{
    private readonly AppointmentService _appointmentService;

    public AppointmentsController(AppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    private int GetCallerUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId) || userId <= 0)
            throw new UnauthorizedAccessException("Invalid user context.");
        return userId;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        try
        {
            var callerId = GetCallerUserId();
            var list = await _appointmentService.GetAllAsync(callerId);
            return Ok(list);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("my-appointments")]
    public async Task<IActionResult> GetMyAppointments()
    {
        try
        {
            var callerId = GetCallerUserId();
            var list = await _appointmentService.GetMyAppointmentsAsync(callerId);
            return Ok(list);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id)
    {
        try
        {
            var callerId = GetCallerUserId();
            var appt = await _appointmentService.GetByIdAsync(id, callerId);
            if (appt == null) return NotFound(new { message = "Appointment not found." });
            return Ok(appt);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateAppointmentVM request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var callerId = GetCallerUserId();
            var result = await _appointmentService.CreateAsync(request, callerId);
            if (!result.Success) return BadRequest(new { message = result.Message });
            return StatusCode(StatusCodes.Status201Created, new { appointmentId = result.Id, message = result.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> UpdateStatus(long id, [FromBody] AppointmentStatusVM request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var callerId = GetCallerUserId();
            var result = await _appointmentService.UpdateStatusAsync(id, request.Status, callerId, request.Notes);
            if (!result.Success)
            {
                if (result.Message == "Appointment not found.") return NotFound(new { message = result.Message });
                return Forbid();
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
