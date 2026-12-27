using MediConnect.UI.Models.DoctorContent;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MediConnect.UI.Controllers;

public class PhotoGalleryController : Controller
{
    private const long MaxImageSizeBytes = 10L * 1024 * 1024;
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };

    private readonly DoctorContentApiClient _api;
    private readonly DoctorApiClient _doctorApiClient;
    private readonly UserSessionService _session;

    public PhotoGalleryController(DoctorContentApiClient api, DoctorApiClient doctorApiClient, UserSessionService session)
    { _api = api; _doctorApiClient = doctorApiClient; _session = session; }

    private IActionResult? EnsureAuth()
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        if (!_session.IsDoctor && !_session.IsSuperAdmin) return StatusCode(StatusCodes.Status403Forbidden);
        return null;
    }

    private static string? ValidateUploadFile(IFormFile? file)
    {
        if (file == null) return null;
        if (file.Length == 0) return "The file is empty.";
        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(ext)) return "Only JPG, JPEG, PNG, GIF, or WEBP images are allowed.";
        if (file.Length > MaxImageSizeBytes) return "Image size cannot exceed 10 MB.";
        return null;
    }

    private static List<IFormFile> CollectUploadFiles(DoctorContentEditVM model)
    {
        var files = new List<IFormFile>();
        if (model.UploadFiles != null)
        {
            foreach (var f in model.UploadFiles)
            {
                if (f != null && (f.Length > 0 || !string.IsNullOrWhiteSpace(f.FileName))) files.Add(f);
            }
        }
        // Keep the legacy single-file field working for older forms/clients.
        if (model.UploadFile != null && (model.UploadFile.Length > 0 || !string.IsNullOrWhiteSpace(model.UploadFile.FileName)))
        {
            files.Add(model.UploadFile);
        }
        return files;
    }

    private static bool ValidateUploadFiles(IEnumerable<IFormFile> files, ModelStateDictionary modelState, string key)
    {
        var valid = true;
        foreach (var file in files)
        {
            var error = ValidateUploadFile(file);
            if (string.IsNullOrWhiteSpace(error)) continue;
            valid = false;
            var name = string.IsNullOrWhiteSpace(file.FileName) ? "Image" : Path.GetFileName(file.FileName);
            modelState.AddModelError(key, $"{name}: {error}");
        }
        return valid;
    }

    private static string SafeFileName(IFormFile file)
        => string.IsNullOrWhiteSpace(file.FileName) ? "Image" : Path.GetFileName(file.FileName);

    private async Task<int?> PopulateLookupsAsync()
    {
        await LoadCategoriesAsync();
        if (_session.IsSuperAdmin) return await LoadDoctorsAsync();
        return null;
    }

    private async Task AttachExistingFilesAsync(long id, DoctorContentEditVM model)
    {
        var (ok, data, _) = await _api.GetByIdAsync(id, _session.GetAccessToken());
        if (ok && data?.Files != null)
        {
            model.Files = data.Files;
        }
    }

    public async Task<IActionResult> Index(string? search, string? status)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        ViewBag.Search = search; ViewBag.Status = status;
        var (ok, data, error) = await _api.GetMyContentsAsync(_session.GetAccessToken(), search, "Image", status);
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data?.Where(x => string.Equals(x.ContentType, "Image", StringComparison.OrdinalIgnoreCase)).ToList() ?? new List<DoctorContentVM>());
    }

    public async Task<IActionResult> Details(long id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || data == null) { TempData["ErrorMessage"] = error ?? "Photo not found."; return RedirectToAction(nameof(Index)); }
        return View(data);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var defaultDoctorId = await PopulateLookupsAsync();
        return View(new DoctorContentEditVM { ContentType = "Image", Visibility = "Public", ContentStatus = "Published", DoctorId = defaultDoctorId });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(262_144_000), RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> Create(DoctorContentEditVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        model.ContentType = "Image";
        // Photos inserted from the admin Photo Gallery are published immediately so they appear on Home/public gallery.
        model.ContentStatus = "Published";

        var files = CollectUploadFiles(model);
        ValidateUploadFiles(files, ModelState, nameof(model.UploadFiles));
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync();
            return View(model);
        }

        // First image is uploaded atomically with the new Content row (existing
        // CreateWithFile mechanism). Remaining images are attached to that same
        // Content through the existing files endpoint.
        model.UploadFile = files.Count > 0 ? files[0] : null;
        var (ok, error, contentId) = await _api.CreateAndGetIdAsync(model, _session.GetAccessToken());
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Photo upload failed. Please try again.");
            await PopulateLookupsAsync();
            return View(model);
        }

        if (files.Count <= 1)
        {
            TempData["SuccessMessage"] = "Photo saved successfully.";
            return RedirectToAction(nameof(Index));
        }

        if (!contentId.HasValue)
        {
            TempData["SuccessMessage"] = "Photo details saved, but the remaining images were not uploaded.";
            TempData["ErrorMessage"] = "The saved photo ID was not returned. Open the photo and upload the remaining images.";
            return RedirectToAction(nameof(Index));
        }

        var uploaded = 1;
        var failures = new List<string>();
        for (var i = 1; i < files.Count; i++)
        {
            var (uploadOk, uploadError) = await _api.UploadFileAsync(contentId.Value, files[i], _session.GetAccessToken(), isPrimary: false);
            if (uploadOk)
            {
                uploaded++;
            }
            else
            {
                failures.Add($"{SafeFileName(files[i])}: {uploadError ?? "Upload failed."}");
            }
        }

        if (failures.Count > 0)
        {
            TempData["SuccessMessage"] = $"{uploaded} of {files.Count} images uploaded.";
            TempData["ErrorMessage"] = $"Some images could not be uploaded. {string.Join(" ", failures)}";
        }
        else
        {
            TempData["SuccessMessage"] = $"{uploaded} images uploaded successfully.";
        }
        return RedirectToAction(nameof(Details), new { id = contentId.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || data == null) { TempData["ErrorMessage"] = error ?? "Photo not found."; return RedirectToAction(nameof(Index)); }
        await PopulateLookupsAsync();
        return View(new DoctorContentEditVM
        {
            ContentId = data.ContentId,
            Title = data.Title,
            CategoryId = data.CategoryId,
            Description = data.Description,
            ContentType = "Image",
            Visibility = data.Visibility,
            ContentStatus = data.ContentStatus,
            AllowDownload = data.AllowDownload,
            RowVersion = data.RowVersion,
            ExternalVideoUrl = data.ExternalVideoUrl,
            SortOrder = data.SortOrder,
            ImageAltText = data.ImageAltText,
            Files = data.Files ?? new()
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(262_144_000), RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> Edit(long id, DoctorContentEditVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        model.ContentId = id;
        model.ContentType = "Image";

        var files = CollectUploadFiles(model);
        ValidateUploadFiles(files, ModelState, nameof(model.UploadFiles));
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync();
            await AttachExistingFilesAsync(id, model);
            return View(model);
        }

        var (ok, error) = await _api.UpdateAsync(id, model, _session.GetAccessToken());
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Update failed.");
            await PopulateLookupsAsync();
            await AttachExistingFilesAsync(id, model);
            return View(model);
        }

        if (files.Count == 0)
        {
            TempData["SuccessMessage"] = "Photo updated successfully.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var uploaded = 0;
        var failures = new List<string>();
        for (var i = 0; i < files.Count; i++)
        {
            var (uploadOk, uploadError) = await _api.UploadFileAsync(id, files[i], _session.GetAccessToken(), isPrimary: i == 0);
            if (uploadOk)
            {
                uploaded++;
            }
            else
            {
                failures.Add($"{SafeFileName(files[i])}: {uploadError ?? "Upload failed."}");
            }
        }

        if (failures.Count > 0)
        {
            TempData["SuccessMessage"] = uploaded > 0 ? $"Photo details updated and {uploaded} image(s) uploaded." : null;
            TempData["ErrorMessage"] = $"Photo details saved, but {failures.Count} image(s) failed to upload. {string.Join(" ", failures)}";
        }
        else
        {
            TempData["SuccessMessage"] = $"Photo details updated and {uploaded} image(s) uploaded successfully.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.DeleteAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Photo deleted successfully." : (error ?? "Delete failed.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFile(long id, long fileId, string? returnAction)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.DeleteFileAsync(id, fileId, _session.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Image deleted successfully." : (error ?? "Delete failed.");
        if (string.Equals(returnAction, "Edit", StringComparison.OrdinalIgnoreCase))
        {
            return RedirectToAction(nameof(Edit), new { id });
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.PublishAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Photo published." : (error ?? "Publish failed.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.UnpublishAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Photo unpublished." : (error ?? "Unpublish failed.");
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
