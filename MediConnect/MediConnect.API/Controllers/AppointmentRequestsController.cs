using MediConnect.API.Services.Appointment;
using MediConnect.API.ViewModels.Appointment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/appointment-requests")]
[Authorize]
public class AppointmentRequestsController : ControllerBase
{
    private readonly AppointmentRequestService _service;
    public AppointmentRequestsController(AppointmentRequestService service) { _service = service; }

    private int GetCallerUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim, out var id) || id <= 0) throw new UnauthorizedAccessException("Invalid user context.");
        return id;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? status, [FromQuery] string? search, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate)
    {
        try
        {
            var (ok, error, data) = await _service.GetAllAsync(GetCallerUserId(), status, search, fromDate, toDate);
            if (!ok) return Forbid();
            return Ok(data);
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id)
    {
        try
        {
            var (ok, error, data) = await _service.GetByIdAsync(id, GetCallerUserId());
            if (!ok && error == "Appointment request not found.") return NotFound(new { message = error });
            if (!ok) return Forbid();
            return Ok(data);
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }

    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> UpdateStatus(long id, [FromBody] UpdateAppointmentRequestStatusVM vm)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var (ok, message) = await _service.UpdateStatusAsync(id, GetCallerUserId(), vm.Status, vm.AdminNotes);
            if (!ok)
            {
                if (message == "Appointment request not found.") return NotFound(new { message });
                if (message == "Access denied.") return Forbid();
                return BadRequest(new { message });
            }
            return Ok(new { message });
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }

    [HttpPost("bulk-confirm")]
    public async Task<IActionResult> BulkConfirm([FromBody] BulkConfirmAppointmentRequestsVM vm)
    {
        if (vm == null) return BadRequest(new { message = "Request body is required." });
        try
        {
            var (ok, message, confirmed, skipped, failed) = await _service.BulkConfirmAsync(GetCallerUserId(), vm.Ids);
            if (!ok && message == "Access denied.") return Forbid();
            if (!ok) return BadRequest(new { message, confirmed, skipped, failed });
            return Ok(new { message, confirmed, skipped, failed });
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }
}
