using MediConnect.API.Services.Content;
using MediConnect.API.ViewModels.Content;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/website-settings")]
[Authorize]
public class WebsiteSettingsController : ControllerBase
{
    private readonly WebsiteSettingService _service;
    public WebsiteSettingsController(WebsiteSettingService service) { _service = service; }

    private int CallerUserId()
    {
        var v = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(v, out var id) ? id : 0;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var (ok, error, data) = await _service.GetAllAsync(CallerUserId());
        if (!ok) return StatusCode(403, new { message = error });
        return Ok(data);
    }

    [HttpPost]
    public async Task<IActionResult> Save([FromBody] WebsiteSettingVM vm)
    {
        var (ok, message) = await _service.SaveAsync(CallerUserId(), vm);
        if (!ok) return BadRequest(new { message });
        return Ok(new { message });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var (ok, message) = await _service.DeleteAsync(CallerUserId(), id);
        if (!ok) return BadRequest(new { message });
        return Ok(new { message });
    }
}
