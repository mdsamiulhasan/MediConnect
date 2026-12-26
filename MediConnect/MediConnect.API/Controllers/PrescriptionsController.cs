using MediConnect.API.Services.Prescription;
using MediConnect.API.ViewModels.Prescription;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/prescriptions")]
[Authorize]
public class PrescriptionsController : ControllerBase
{
    private readonly PrescriptionService _service;
    public PrescriptionsController(PrescriptionService service) { _service = service; }

    private int GetCallerUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim, out var id) || id <= 0) throw new UnauthorizedAccessException("Invalid user context.");
        return id;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        try
        {
            var (ok, error, data) = await _service.GetAllAsync(GetCallerUserId());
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
            if (!ok && error == "Prescription not found.") return NotFound(new { message = error });
            if (!ok) return Forbid();
            return Ok(data);
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePrescriptionVM vm)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var (ok, error, id) = await _service.CreateAsync(vm, GetCallerUserId());
            if (!ok) return BadRequest(new { message = error });
            return StatusCode(StatusCodes.Status201Created, new { prescriptionId = id });
        }
        catch (UnauthorizedAccessException) { return Unauthorized(); }
    }
}
