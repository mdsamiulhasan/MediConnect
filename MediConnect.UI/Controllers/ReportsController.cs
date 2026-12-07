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
    public async Task<IActionResult> Export(DateOnly? from, DateOnly? to)
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        if (from.HasValue != to.HasValue || (from.HasValue && (from > to || to > DateOnly.FromDateTime(DateTime.Today) || to!.Value.DayNumber - from!.Value.DayNumber > 365))) return BadRequest();
        var (ok, data, type) = await _api.CsvAsync(_session.GetAccessToken(), from, to);
        if (!ok || data is null) return Forbid();
        return File(data, type ?? "text/csv", "mediconnect-report.csv");
    }
}
