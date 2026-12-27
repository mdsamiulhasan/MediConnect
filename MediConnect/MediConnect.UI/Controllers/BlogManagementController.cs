using MediConnect.UI.Models.DoctorContent;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class BlogManagementController : Controller
{
    private readonly DoctorContentApiClient _api;
    private readonly DoctorApiClient _doctorApiClient;
    private readonly UserSessionService _session;

    public BlogManagementController(DoctorContentApiClient api, DoctorApiClient doctorApiClient, UserSessionService session)
    { _api = api; _doctorApiClient = doctorApiClient; _session = session; }

    private IActionResult? EnsureAuth()
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        if (!_session.IsDoctor && !_session.IsSuperAdmin) return StatusCode(StatusCodes.Status403Forbidden);
        return null;
    }

    public async Task<IActionResult> Index(string? search, string? status)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        ViewBag.Search = search; ViewBag.Status = status;
        var (ok, data, error) = await _api.GetMyContentsAsync(_session.GetAccessToken(), search, "Article", status);
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data?.Where(x => string.Equals(x.ContentType, "Article", StringComparison.OrdinalIgnoreCase)).ToList() ?? new List<DoctorContentVM>());
    }

    public async Task<IActionResult> Details(long id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || data == null) { TempData["ErrorMessage"] = error ?? "Blog post not found."; return RedirectToAction(nameof(Index)); }
        return View(data);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        await LoadCategoriesAsync(); await LoadBlogCategoriesAsync();
        int? defaultDoctorId = null;
        if (_session.IsSuperAdmin) defaultDoctorId = await LoadDoctorsAsync();
        return View(new DoctorContentEditVM { ContentType = "Article", Visibility = "Public", ContentStatus = "Published", DoctorId = defaultDoctorId });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(262_144_000), RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> Create(DoctorContentEditVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        model.ContentType = "Article";
        if (!ModelState.IsValid) { await LoadCategoriesAsync(); await LoadBlogCategoriesAsync(); if (_session.IsSuperAdmin) await LoadDoctorsAsync(); return View(model); }
        var (ok, error) = await _api.CreateAsync(model, _session.GetAccessToken());
        if (!ok) { ModelState.AddModelError(string.Empty, error ?? "Save failed."); await LoadCategoriesAsync(); await LoadBlogCategoriesAsync(); if (_session.IsSuperAdmin) await LoadDoctorsAsync(); return View(model); }
        TempData["SuccessMessage"] = "Blog article saved successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || data == null) { TempData["ErrorMessage"] = error ?? "Blog post not found."; return RedirectToAction(nameof(Index)); }
        await LoadCategoriesAsync(); await LoadBlogCategoriesAsync();
        var vm = new DoctorContentEditVM { ContentId = data.ContentId, Title = data.Title, CategoryId = data.CategoryId, Description = data.Description, ContentType = "Article", Visibility = data.Visibility, ContentStatus = data.ContentStatus, AllowDownload = data.AllowDownload, RowVersion = data.RowVersion };
        var (bOk, blog, _) = await _api.GetBlogByContentIdAsync(id, _session.GetAccessToken());
        if (bOk && blog != null) { vm.BlogCategoryId = blog.BlogCategoryId; vm.Summary = blog.Summary; vm.SeoTitle = blog.SeoTitle; vm.SeoDescription = blog.SeoDescription; vm.FeaturedImageAltText = blog.FeaturedImageAltText; }
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, DoctorContentEditVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        model.ContentType = "Article";
        if (!ModelState.IsValid) { model.ContentId = id; await LoadCategoriesAsync(); await LoadBlogCategoriesAsync(); return View(model); }
        var (ok, error) = await _api.UpdateAsync(id, model, _session.GetAccessToken());
        if (!ok) { ModelState.AddModelError(string.Empty, error ?? "Update failed."); model.ContentId = id; await LoadCategoriesAsync(); await LoadBlogCategoriesAsync(); return View(model); }
        if (model.UploadFile is { Length: > 0 })
        {
            var (uok, uerr) = await _api.UploadFileAsync(id, model.UploadFile, _session.GetAccessToken(), isPrimary: true);
            if (!uok) { ModelState.AddModelError(string.Empty, uerr ?? "Updated but image upload failed."); model.ContentId = id; await LoadCategoriesAsync(); await LoadBlogCategoriesAsync(); return View(model); }
        }
        TempData["SuccessMessage"] = "Blog article updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.DeleteAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Blog article deleted successfully." : (error ?? "Delete failed.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.PublishAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Blog article published." : (error ?? "Publish failed.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(long id, string? rowVersion)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.UnpublishAsync(id, _session.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Blog article unpublished." : (error ?? "Unpublish failed.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Categories()
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetBlogCategoriesAdminAsync(_session.GetAccessToken());
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data ?? new List<MediConnect.UI.Models.Blog.BlogCategoryVM>());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(MediConnect.UI.Models.Blog.BlogCategoryVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = model.BlogCategoryId > 0
            ? await _api.UpdateBlogCategoryAsync(model, _session.GetAccessToken())
            : await _api.CreateBlogCategoryAsync(model, _session.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? (model.BlogCategoryId > 0 ? "Category updated." : "Category created.") : (error ?? "Save failed.");
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _api.DeleteBlogCategoryAsync(id, _session.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Category deleted." : (error ?? "Delete failed.");
        return RedirectToAction(nameof(Categories));
    }

    private async Task LoadCategoriesAsync() { var (ok, data, _) = await _api.GetCategoriesAsync(_session.GetAccessToken()); ViewBag.Categories = ok ? data ?? new() : new List<ContentCategoryVM>(); }
    private async Task LoadBlogCategoriesAsync() { var (ok, data, _) = await _api.GetBlogCategoriesAsync(); ViewBag.BlogCategories = ok ? data ?? new() : new List<MediConnect.UI.Models.Blog.BlogCategoryVM>(); }
    private async Task<int?> LoadDoctorsAsync() { var (ok, data, _) = await _doctorApiClient.GetAllAsync(_session.GetAccessToken()); var doctors = ok ? data?.Where(d => d.IsActive).ToList() ?? new() : new(); ViewBag.Doctors = doctors; return doctors.FirstOrDefault()?.DoctorId; }
}

