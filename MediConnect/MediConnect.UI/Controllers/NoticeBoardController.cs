using System.Net;
using MediConnect.UI.Models;
using MediConnect.UI.Models.NoticeBoard;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class NoticeBoardController : Controller
{
    private const string MenuCode = "NOTICE_BOARD";

    private readonly NoticeBoardApiClient _api;
    private readonly MenuApiClient _menuApi;
    private readonly UserSessionService _session;

    public NoticeBoardController(
        NoticeBoardApiClient api,
        MenuApiClient menuApi,
        UserSessionService session)
    {
        _api = api;
        _menuApi = menuApi;
        _session = session;
    }

    private async Task<(IActionResult? Denied, UserMenuVM? Permissions, string Token)> AuthorizeAsync(string action)
    {
        if (!_session.IsAuthenticated)
            return (RedirectToAction("Login", "Account"), null, string.Empty);

        var token = _session.GetAccessToken() ?? string.Empty;
        var (status, perms) = await _menuApi.GetMyMenuPermissionsAsync(MenuCode, token, HttpContext.RequestAborted);
        if (status is MenuApiStatus.Unauthorized or MenuApiStatus.NotAuthenticated)
            return (RedirectToAction("Login", "Account"), null, string.Empty);
        if (status != MenuApiStatus.Success || perms == null)
            return (StatusCode(StatusCodes.Status403Forbidden), null, string.Empty);

        var allowed = action switch
        {
            "VIEW" => perms.CanView,
            "ADD" => perms.CanAdd,
            "EDIT" => perms.CanEdit,
            "DELETE" => perms.CanDelete,
            _ => false
        };

        return allowed ? (null, perms, token) : (StatusCode(StatusCodes.Status403Forbidden), perms, token);
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? category, byte? priority, string? status)
    {
        var (denied, perms, token) = await AuthorizeAsync("VIEW");
        if (denied != null) return denied;

        ViewBag.Permissions = perms;
        ViewBag.Search = search ?? string.Empty;
        ViewBag.Category = category ?? string.Empty;
        ViewBag.Priority = priority?.ToString() ?? string.Empty;
        ViewBag.Status = status ?? string.Empty;

        var (ok, statusCode, data, error) = await _api.GetAllAsync(
            token, search, category, priority, status, HttpContext.RequestAborted);

        if (statusCode == HttpStatusCode.Unauthorized) return RedirectToAction("Login", "Account");
        if (statusCode == HttpStatusCode.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);

        ViewBag.ErrorMessage = ok ? null : error;
        return View(data ?? new List<NoticeBoardVM>());
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var (denied, perms, token) = await AuthorizeAsync("VIEW");
        if (denied != null) return denied;

        var (ok, statusCode, data, error) = await _api.GetByIdAsync(id, token, HttpContext.RequestAborted);
        if (statusCode == HttpStatusCode.Unauthorized) return RedirectToAction("Login", "Account");
        if (statusCode == HttpStatusCode.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Notice not found.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.Permissions = perms;
        return View(data);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var (denied, _, _) = await AuthorizeAsync("ADD");
        if (denied != null) return denied;

        return View(new SaveNoticeBoardVM { Priority = 0, IsPublished = false });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SaveNoticeBoardVM model)
    {
        var (denied, _, token) = await AuthorizeAsync("ADD");
        if (denied != null) return denied;

        if (!ModelState.IsValid) return View(model);

        var (ok, statusCode, _, error) = await _api.CreateAsync(model, token, HttpContext.RequestAborted);
        if (statusCode == HttpStatusCode.Unauthorized) return RedirectToAction("Login", "Account");
        if (statusCode == HttpStatusCode.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Unable to create notice.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Notice created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var (denied, _, token) = await AuthorizeAsync("EDIT");
        if (denied != null) return denied;

        var (ok, statusCode, data, error) = await _api.GetByIdAsync(id, token, HttpContext.RequestAborted);
        if (statusCode == HttpStatusCode.Unauthorized) return RedirectToAction("Login", "Account");
        if (statusCode == HttpStatusCode.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Notice not found.";
            return RedirectToAction(nameof(Index));
        }

        var vm = new SaveNoticeBoardVM
        {
            NoticeBoardId = data.NoticeBoardId,
            Title = data.Title,
            Content = data.Content,
            Category = data.Category,
            Priority = data.Priority,
            IsPinned = data.IsPinned,
            IsPublished = data.IsPublished,
            PublishFromLocal = ToLocalInputValue(data.PublishFromUtc),
            PublishToLocal = ToLocalInputValue(data.PublishToUtc)
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SaveNoticeBoardVM model)
    {
        var (denied, _, token) = await AuthorizeAsync("EDIT");
        if (denied != null) return denied;

        model.NoticeBoardId = id;
        if (!ModelState.IsValid) return View(model);

        var (ok, statusCode, error) = await _api.UpdateAsync(id, model, token, HttpContext.RequestAborted);
        if (statusCode == HttpStatusCode.Unauthorized) return RedirectToAction("Login", "Account");
        if (statusCode == HttpStatusCode.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Unable to update notice.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Notice updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePublish(int id, bool isPublished, string? returnTo)
    {
        var (denied, _, token) = await AuthorizeAsync("EDIT");
        if (denied != null) return denied;

        var (ok, statusCode, error) = await _api.SetPublishedAsync(id, isPublished, token, HttpContext.RequestAborted);
        if (statusCode == HttpStatusCode.Unauthorized) return RedirectToAction("Login", "Account");
        if (statusCode == HttpStatusCode.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);

        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok
            ? (isPublished ? "Notice published." : "Notice moved to draft.")
            : (error ?? "Unable to update publish status.");

        return string.Equals(returnTo, "Details", StringComparison.OrdinalIgnoreCase)
            ? RedirectToAction(nameof(Details), new { id })
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePin(int id, bool isPinned, string? returnTo)
    {
        var (denied, _, token) = await AuthorizeAsync("EDIT");
        if (denied != null) return denied;

        var (ok, statusCode, error) = await _api.SetPinnedAsync(id, isPinned, token, HttpContext.RequestAborted);
        if (statusCode == HttpStatusCode.Unauthorized) return RedirectToAction("Login", "Account");
        if (statusCode == HttpStatusCode.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);

        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok
            ? (isPinned ? "Notice pinned." : "Notice unpinned.")
            : (error ?? "Unable to update pin status.");

        return string.Equals(returnTo, "Details", StringComparison.OrdinalIgnoreCase)
            ? RedirectToAction(nameof(Details), new { id })
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var (denied, _, token) = await AuthorizeAsync("DELETE");
        if (denied != null) return denied;

        var (ok, statusCode, error) = await _api.DeleteAsync(id, token, HttpContext.RequestAborted);
        if (statusCode == HttpStatusCode.Unauthorized) return RedirectToAction("Login", "Account");
        if (statusCode == HttpStatusCode.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);

        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok
            ? "Notice deleted successfully."
            : (error ?? "Unable to delete notice.");

        return RedirectToAction(nameof(Index));
    }

    private static DateTime? ToLocalInputValue(DateTime? utc)
    {
        if (!utc.HasValue) return null;
        var local = DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc).ToLocalTime();
        return new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, DateTimeKind.Local);
    }
}
