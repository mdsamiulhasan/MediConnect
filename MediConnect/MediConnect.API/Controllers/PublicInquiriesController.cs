using MediConnect.API.Services.Public;
using MediConnect.API.ViewModels.Public;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/public")]
[AllowAnonymous]
public class PublicInquiriesController : ControllerBase
{
    private readonly PublicInquiryService _service;
    public PublicInquiriesController(PublicInquiryService service) { _service = service; }

    [HttpPost("contact")]
    public async Task<IActionResult> Contact([FromBody] PublicContactRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var (ok, message) = await _service.SubmitContactAsync(request);
        if (!ok) return BadRequest(new { message });
        return Ok(new { message });
    }

    [HttpPost("appointment-request")]
    public async Task<IActionResult> AppointmentRequest([FromBody] PublicAppointmentRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var (ok, message) = await _service.SubmitAppointmentRequestAsync(request);
        if (!ok) return BadRequest(new { message });
        return Ok(new { message });
    }
}
