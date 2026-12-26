using MediConnect.UI.Models.Content;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class WebsiteSettingsController : Controller
{
    private readonly WebsiteSettingApiClient _api;
    private readonly UserSessionService _session;
    public WebsiteSettingsController(WebsiteSettingApiClient api, UserSessionService session) { _api = api; _session = session; }

    public async Task<IActionResult> Index()
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        var (ok, data, error) = await _api.GetAllAsync(_session.GetAccessToken());
        if (!ok) ViewBag.ErrorMessage = error ?? "Unable to load website settings.";
        return View(data ?? new List<WebsiteSettingVM>());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(WebsiteSettingVM vm)
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        var (ok, message) = await _api.SaveAsync(vm, _session.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message ?? (ok ? "Saved." : "Save failed.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        var (ok, message) = await _api.DeleteAsync(id, _session.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message ?? (ok ? "Deleted." : "Delete failed.");
        return RedirectToAction(nameof(Index));
    }
}
