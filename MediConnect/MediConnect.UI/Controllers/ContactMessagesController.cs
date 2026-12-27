using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class ContactMessagesController : Controller
{
    private readonly ContactMessageApiClient _api;
    private readonly UserSessionService _userSession;

    public ContactMessagesController(ContactMessageApiClient api, UserSessionService userSession)
    {
        _api = api;
        _userSession = userSession;
    }

    private IActionResult? EnsureAuthenticated()
    {
        if (!_userSession.IsAuthenticated) return RedirectToAction("Login", "Account");
        if (!_userSession.IsSuperAdmin) return StatusCode(StatusCodes.Status403Forbidden);
        return null;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, DateTime? fromDate, DateTime? toDate, string? readStatus)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        bool? isRead = readStatus?.ToLowerInvariant() switch
        {
            "read" => true,
            "unread" => false,
            _ => null
        };

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _api.GetAllAsync(token, search, fromDate, toDate, isRead);

        ViewBag.Search = search ?? string.Empty;
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd") ?? string.Empty;
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd") ?? string.Empty;
        ViewBag.ReadStatus = readStatus ?? string.Empty;

        if (!ok)
        {
            ViewBag.ErrorMessage = error ?? "Unable to load contact messages.";
            return View(new List<MediConnect.UI.Models.Contact.ContactMessageVM>());
        }
        return View(data ?? new List<MediConnect.UI.Models.Contact.ContactMessageVM>());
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
            TempData["ErrorMessage"] = error ?? "Contact message not found.";
            return RedirectToAction(nameof(Index));
        }

        // auto-mark as read when opened (best effort)
        if (!data.IsRead)
        {
            await _api.SetReadStatusAsync(id, true, token);
            data.IsRead = true;
        }

        return View(data);
    }
    
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetReadStatus(long id, bool isRead)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, error) = await _api.SetReadStatusAsync(id, isRead, token);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? (isRead ? "Message marked as read." : "Message marked as unread.") : (error ?? "Failed to update message.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
