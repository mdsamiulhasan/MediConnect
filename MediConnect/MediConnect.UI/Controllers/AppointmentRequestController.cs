using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class AppointmentRequestController : Controller
{
    private readonly AppointmentRequestApiClient _api;
    private readonly UserSessionService _userSession;

    public AppointmentRequestController(AppointmentRequestApiClient api, UserSessionService userSession)
    {
        _api = api;
        _userSession = userSession;
    }

    private IActionResult? EnsureAuthenticated()
    {
        if (!_userSession.IsAuthenticated) return RedirectToAction("Login", "Account");
        if (!_userSession.IsSuperAdmin) return Forbid();
        return null;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? status, string? search, DateTime? fromDate, DateTime? toDate)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _api.GetAllAsync(token, status, search, fromDate, toDate);
        ViewBag.Status = status ?? string.Empty;
        ViewBag.Search = search ?? string.Empty;
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd") ?? string.Empty;
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd") ?? string.Empty;
        if (!ok)
        {
            ViewBag.ErrorMessage = error ?? "Unable to load appointment requests.";
            return View(new List<MediConnect.UI.Models.Appointment.AppointmentRequestVM>());
        }
        return View(data ?? new List<MediConnect.UI.Models.Appointment.AppointmentRequestVM>());
    }

    [HttpGet]
    public async Task<IActionResult> Details(long id)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _api.GetByIdAsync(id, token);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Appointment request not found.";
            return RedirectToAction(nameof(Index));
        }
        return View(data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(long id, string status, string? adminNotes)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, error) = await _api.UpdateStatusAsync(id, status, adminNotes, token);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok
            ? (string.Equals(status, "Confirmed", StringComparison.OrdinalIgnoreCase)
                ? "Appointment request confirmed and moved to Appointments."
                : $"Appointment request marked as {status}.")
            : (error ?? "Failed to update status.");

        // Confirmed requests are removed from the request grid (they live in Appointments).
        if (ok && string.Equals(status, "Confirmed", StringComparison.OrdinalIgnoreCase))
            return RedirectToAction(nameof(Index));

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkConfirm(List<long> selectedIds, string? status, string? search, DateTime? fromDate, DateTime? toDate)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var ids = selectedIds?.Where(x => x > 0).Distinct().ToList() ?? new List<long>();
        if (ids.Count == 0)
        {
            TempData["ErrorMessage"] = "Select at least one appointment request to confirm.";
            return RedirectToAction(nameof(Index), new { status, search, fromDate = fromDate?.ToString("yyyy-MM-dd"), toDate = toDate?.ToString("yyyy-MM-dd") });
        }

        var token = _userSession.GetAccessToken();
        var (ok, message, confirmed, _, failed) = await _api.BulkConfirmAsync(ids, token);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message ?? (ok ? "Selected appointment requests confirmed." : "Bulk confirmation failed.");
        return RedirectToAction(nameof(Index), new { status, search, fromDate = fromDate?.ToString("yyyy-MM-dd"), toDate = toDate?.ToString("yyyy-MM-dd") });
    }
}
