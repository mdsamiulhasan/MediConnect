using MediConnect.API.Repositories.Doctor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/public/doctors")]
public sealed class PublicDoctorsController : ControllerBase
{
    private readonly PublicDoctorRepository _repository;
    private readonly ILogger<PublicDoctorsController> _logger;
    public PublicDoctorsController(PublicDoctorRepository repository, ILogger<PublicDoctorsController> logger) { _repository = repository; _logger = logger; }

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? search, [FromQuery] string? specialty,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 12)
    {
        if (page < 1 || pageSize is < 1 or > 50 || page > int.MaxValue / pageSize + 1 || (search?.Length ?? 0) > 100 || (specialty?.Length ?? 0) > 100)
            return BadRequest(new { message = "Invalid search or pagination parameters." });
        try { return Ok(await _repository.SearchAsync(search, specialty, page, pageSize)); }
        catch (SqlException ex) when (ex.Number == 207)
        {
            _logger.LogWarning("Public Doctor visibility schema is not installed (SQL error {SqlErrorNumber}).", ex.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Public Doctor listings are not configured." });
        }
    }

    [HttpGet("site-profile")]
    public async Task<IActionResult> GetSiteProfile()
    {
        try
        {
            var doctor = await _repository.GetSiteProfileAsync();
            return doctor is null ? NotFound() : Ok(doctor);
        }
        catch (SqlException ex) when (ex.Number == 207)
        {
            _logger.LogWarning("Public Doctor visibility schema is not installed (SQL error {SqlErrorNumber}).", ex.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Public Doctor profile is not configured." });
        }
    }

    [HttpGet("{slug}")]
    public async Task<IActionResult> Get(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > 220) return NotFound();
        try
        {
            var doctor = await _repository.GetAsync(slug);
            return doctor is null ? NotFound() : Ok(doctor);
        }
        catch (SqlException ex) when (ex.Number == 207)
        {
            _logger.LogWarning("Public Doctor visibility schema is not installed (SQL error {SqlErrorNumber}).", ex.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Public Doctor listings are not configured." });
        }
    }
}
