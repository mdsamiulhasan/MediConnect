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
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status = null,
        [FromQuery] string? dateFilter = null,
        [FromQuery] string? filter = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDir = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 0)
    {
        try
        {
            var callerId = GetCallerUserId();
            var result = await _appointmentService.QueryAsync(
                callerId, status, filter ?? dateFilter, fromDate, toDate, search, sortBy, sortDir, page, pageSize);
            SetPagingHeaders(result.TotalCount, result.Page, result.PageSize, result.TotalPages);
            return Ok(result.Items);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("my-appointments")]
    public async Task<IActionResult> GetMyAppointments(
        [FromQuery] string? status = null,
        [FromQuery] string? dateFilter = null,
        [FromQuery] string? filter = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDir = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 0)
    {
        try
        {
            var callerId = GetCallerUserId();
            var result = await _appointmentService.QueryMyAppointmentsAsync(
                callerId, status, filter ?? dateFilter, fromDate, toDate, search, sortBy, sortDir, page, pageSize);
            SetPagingHeaders(result.TotalCount, result.Page, result.PageSize, result.TotalPages);
            return Ok(result.Items);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    private void SetPagingHeaders(int totalCount, int page, int pageSize, int totalPages)
    {
        Response.Headers["X-Total-Count"] = totalCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Page"] = page.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Page-Size"] = pageSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Total-Pages"] = totalPages.ToString(System.Globalization.CultureInfo.InvariantCulture);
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
