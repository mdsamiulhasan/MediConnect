using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;
namespace MediConnect.UI.Controllers;
public sealed class ReportsController : Controller
{
    private readonly ReportsApiClient _api; private readonly UserSessionService _session;
    public ReportsController(ReportsApiClient api, UserSessionService session) { _api=api; _session=session; }
    [HttpGet]
    public IActionResult Index() => _session.IsAuthenticated ? View() : RedirectToAction("Login", "Account");
    [HttpGet]
    public async Task<IActionResult> Export(DateOnly? from, DateOnly? to, string? preset)
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        preset=string.IsNullOrWhiteSpace(preset)?"last30":preset;
        if (preset.Equals("custom",StringComparison.OrdinalIgnoreCase)
            ? (!from.HasValue||!to.HasValue||from>to||to>DateOnly.FromDateTime(DateTime.UtcNow)||to!.Value.DayNumber-from!.Value.DayNumber>365)
            : from.HasValue||to.HasValue) return BadRequest("Invalid report date range.");
        var (ok, data, type, status) = await _api.CsvAsync(_session.GetAccessToken(), from, to,preset);
        if (!ok || data is null) return status==(int)System.Net.HttpStatusCode.Forbidden?StatusCode(StatusCodes.Status403Forbidden):StatusCode(status==0?503:status,"Report export is unavailable or the request was invalid.");
        return File(data, type ?? "text/csv", "mediconnect-report.csv");
    }
}
