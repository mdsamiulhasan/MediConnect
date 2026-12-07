using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public sealed class PublicDoctorsController : Controller
{
    private readonly PublicDoctorApiClient _api;
    public PublicDoctorsController(PublicDoctorApiClient api) => _api = api;

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? specialty, int page = 1)
    {
        if (page < 1 || page > int.MaxValue / 12 + 1 || (search?.Length ?? 0) > 100 || (specialty?.Length ?? 0) > 100) return BadRequest();
        try
        {
            var result = await _api.SearchAsync(search, specialty, page, 12);
            if (result is null) { ViewBag.ErrorMessage = "The doctor directory is temporarily unavailable."; return View(new Models.PublicDoctorPageVM()); }
            ViewBag.Search = search; ViewBag.Specialty = specialty;
            return View(result);
        }
        catch (HttpRequestException) { ViewBag.ErrorMessage = "The doctor directory is temporarily unavailable."; return View(new Models.PublicDoctorPageVM()); }
    }

    [HttpGet("public/doctors/{slug}")]
    public async Task<IActionResult> Details(string slug)
    {
        try
        {
            var profile = await _api.GetAsync(slug);
            return profile is null ? NotFound() : View(profile);
        }
        catch (HttpRequestException) { return StatusCode(503); }
    }

    [HttpGet("public/content/{id:long}")]
    public async Task<IActionResult> Content(long id)
    {
        try
        {
            var content = await _api.GetContentAsync(id);
            if (content is null) return NotFound();
            ViewBag.GetFileUrl = (Func<long, string>)(fileId => _api.GetFileUrl(id, fileId));
            return View(content);
        }
        catch (HttpRequestException) { return StatusCode(503); }
    }
}
