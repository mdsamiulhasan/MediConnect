using System.Security.Claims;
using MediConnect.API.Filters;
using MediConnect.API.Services.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
[RequirePermission("DASHBOARD.VIEW")]
[RequireMenuPermission("VIEW", "DASHBOARD")]
public sealed class DashboardController : ControllerBase
{
    private readonly DashboardService _dashboardService;

    public DashboardController(DashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview([FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        if (from.HasValue != to.HasValue)
            return BadRequest(new { message = "Both from and to dates are required for a custom range." });

        var today = DateOnly.FromDateTime(DateTime.Today);
        var fromDate = from ?? new DateOnly(today.Year, 1, 1);
        var toDate = to ?? today;
        if (fromDate > toDate)
            return BadRequest(new { message = "The start date must be on or before the end date." });
        if (toDate > today)
            return BadRequest(new { message = "Dashboard date ranges cannot end in the future." });
        if (toDate.DayNumber - fromDate.DayNumber > 365)
            return BadRequest(new { message = "Dashboard date ranges cannot exceed 366 days." });

        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim, out var userId) || userId <= 0) return Unauthorized();

        try
        {
            return Ok(await _dashboardService.GetOverviewAsync(userId, fromDate, toDate));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
