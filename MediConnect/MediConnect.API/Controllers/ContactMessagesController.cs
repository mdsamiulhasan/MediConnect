using MediConnect.API.Services.Contact;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/contact-messages")]
[Authorize]
public class ContactMessagesController : ControllerBase
{
    private readonly ContactMessageService _service;
    public ContactMessagesController(ContactMessageService service) { _service = service; }

    private int GetCallerUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim, out var id) || id <= 0) throw new UnauthorizedAccessException("Invalid user context.");
        return id;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] bool? isRead)
    {
        try
        {
            var (ok, error, data) = await _service.GetAllAsync(GetCallerUserId(), search, fromDate, toDate, isRead);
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
            if (!ok && error == "Contact message not found.") return NotFound(new { message = error });
            if (!ok) return Forbid();
            return Ok(data);
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }

    [HttpPatch("{id:long}/read-status")]
    public async Task<IActionResult> SetReadStatus(long id, [FromBody] SetContactMessageReadVM vm)
    {
        try
        {
            var (ok, message) = await _service.SetReadStatusAsync(id, GetCallerUserId(), vm.IsRead);
            if (!ok)
            {
                if (message == "Contact message not found.") return NotFound(new { message });
                if (message == "Access denied.") return Forbid();
                return BadRequest(new { message });
            }
            return Ok(new { message });
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }
}

public class SetContactMessageReadVM
{
    public bool IsRead { get; set; }
}
