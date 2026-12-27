using MediConnect.UI.Models.DoctorContent;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class VideoGalleryController : Controller
{
    private readonly DoctorContentApiClient _api;
    private readonly DoctorApiClient _doctorApiClient;
    private readonly UserSessionService _session;
    private readonly MenuApiClient _menuApiClient;

    public VideoGalleryController(DoctorContentApiClient api, DoctorApiClient doctorApiClient, UserSessionService session, MenuApiClient menuApiClient)
    { _api = api; _doctorApiClient = doctorApiClient; _session = session; _menuApiClient = menuApiClient; }

    private IActionResult? EnsureAuth()
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        if (!_session.IsDoctor && !_session.IsSuperAdmin) return StatusCode(StatusCodes.Status403Forbidden);
        return null;
    }

    private static string? ValidateUploadFile(IFormFile? file)
    {
        if (file == null || file.Length == 0) return null;
        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp4", ".webm", ".mov" };
        if (!allowed.Contains(ext)) return "Only MP4, WebM and MOV video formats are allowed.";
        if (file.Length > 250L * 1024 * 1024) return "Video size cannot exceed 250 MB.";
        return null;
    }

    public async Task<IActionResult> Index(string? search, string? status)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        ViewBag.Search = search; ViewBag.Status = status;
        var (ok, data, error) = await _api.GetMyContentsAsync(_session.GetAccessToken(), search, "Video", status);
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data?.Where(x => string.Equals(x.ContentType, "Video", StringComparison.OrdinalIgnoreCase)).ToList() ?? new List<DoctorContentVM>());
    }

    public async Task<IActionResult> Details(long id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || data == null) { TempData["ErrorMessage"] = error ?? "Video not found."; return RedirectToAction(nameof(Index)); }
        return View(data);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        await LoadCategoriesAsync();
        int? defaultDoctorId = null;
        if (_session.IsSuperAdmin) defaultDoctorId = await LoadDoctorsAsync();
        return View(new DoctorContentEditVM { ContentType = "Video", Visibility = "Public", ContentStatus = "Published", DoctorId = defaultDoctorId });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(262_144_000), RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> Create(DoctorContentEditVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        model.ContentType = "Video";
        // Videos inserted from the admin Video Gallery are published immediately so they appear on Home/public gallery.
        model.ContentStatus = "Published";
        var fileError = ValidateUploadFile(model.UploadFile);
        if (!string.IsNullOrWhiteSpace(fileError)) ModelState.AddModelError(nameof(model.UploadFile), fileError);
        if (!ModelState.IsValid) { await LoadCategoriesAsync(); if (_session.IsSuperAdmin) await LoadDoctorsAsync(); return View(model); }
        var (ok, error) = await _api.CreateAsync(model, _session.GetAccessToken());
        if (!ok) { ModelState.AddModelError(string.Empty, error ?? "Upload failed."); await LoadCategoriesAsync(); if (_session.IsSuperAdmin) await LoadDoctorsAsync(); return View(model); }
        TempData["SuccessMessage"] = "Video saved successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || data == null) { TempData["ErrorMessage"] = error ?? "Video not found."; return RedirectToAction(nameof(Index)); }
        await LoadCategoriesAsync();
        return View(new DoctorContentEditVM { ContentId = data.ContentId, Title = data.Title, CategoryId = data.CategoryId, Description = data.Description, ContentType = "Video", Visibility = data.Visibility, ContentStatus = data.ContentStatus, AllowDownload = data.AllowDownload, RowVersion = data.RowVersion, ExternalVideoUrl = data.ExternalVideoUrl, SortOrder = data.SortOrder, ImageAltText = data.ImageAltText });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, DoctorContentEditVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        model.ContentType = "Video";
        if (!ModelState.IsValid) { model.ContentId = id; await LoadCategoriesAsync(); return View(model); }
        var (ok, error) = await _api.UpdateAsync(id, model, _session.GetAccessToken());
        if (!ok) { ModelState.AddModelError(string.Empty, error ?? "Update failed."); model.ContentId = id; await LoadCategoriesAsync(); return View(model); }
        if (model.UploadFile is { Length: > 0 })
        {
            var (uok, uerr) = await _api.UploadFileAsync(id, model.UploadFile, _session.GetAccessToken(), isPrimary: true);
            if (!uok) { ModelState.AddModelError(string.Empty, uerr ?? "Video updated but file upload failed."); model.ContentId = id; await LoadCategoriesAsync(); return View(model); }
        }
        TempData["SuccessMessage"] = "Video updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.DeleteAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Video deleted successfully." : (error ?? "Delete failed.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.PublishAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Video published." : (error ?? "Publish failed.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.UnpublishAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Video unpublished." : (error ?? "Unpublish failed.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task LoadCategoriesAsync()
    {
        var (ok, data, _) = await _api.GetCategoriesAsync(_session.GetAccessToken());
        ViewBag.Categories = ok ? data ?? new List<ContentCategoryVM>() : new List<ContentCategoryVM>();
    }

    private async Task<int?> LoadDoctorsAsync()
    {
        var (ok, data, _) = await _doctorApiClient.GetAllAsync(_session.GetAccessToken());
        var doctors = ok ? data?.Where(d => d.IsActive).ToList() ?? new() : new();
        ViewBag.Doctors = doctors;
        return doctors.FirstOrDefault()?.DoctorId;
    }
}

