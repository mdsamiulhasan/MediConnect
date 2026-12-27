using MediConnect.UI.Models.Doctor;
using MediConnect.UI.Models.DoctorContent;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class DoctorContentController : Controller
{
    private readonly DoctorContentApiClient _doctorContentApiClient;
    private readonly DoctorApiClient _doctorApiClient;
    private readonly UserSessionService _userSession;
    private readonly MenuApiClient _menuApiClient;

    public DoctorContentController(DoctorContentApiClient doctorContentApiClient, DoctorApiClient doctorApiClient, UserSessionService userSession, MenuApiClient menuApiClient)
    {
        _doctorContentApiClient = doctorContentApiClient;
        _doctorApiClient = doctorApiClient;
        _userSession = userSession;
        _menuApiClient = menuApiClient;
    }

    private static bool IsVideo(IFormFile? file, string? contentType)
    {
        if (string.Equals(contentType, "Video", StringComparison.OrdinalIgnoreCase)) return true;
        var ext = Path.GetExtension(file?.FileName ?? string.Empty).ToLowerInvariant();
        return ext is ".mp4" or ".webm" or ".mov";
    }

    private static string? ValidateUploadFile(IFormFile? file, string? contentType)
    {
        if (file == null || file.Length == 0) return null;

        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        var isVideo = IsVideo(file, contentType);
        var isImage = (file.ContentType ?? string.Empty).StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                      || new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" }.Contains(ext);

        if (isVideo)
        {
            var allowedVideo = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp4", ".webm", ".mov" };
            if (!allowedVideo.Contains(ext))
                return "Only MP4, WebM and MOV video formats are allowed.";
            if (file.Length > 250L * 1024 * 1024)
                return "Video size cannot exceed 250 MB.";
            return null;
        }

        if (isImage)
        {
            if (file.Length > 10L * 1024 * 1024)
                return "Image size cannot exceed 10 MB.";
            return null;
        }

        var docExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".pdf", ".txt", ".csv", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx" };
        if (docExts.Contains(ext))
        {
            if (file.Length > 20L * 1024 * 1024)
                return "Document size cannot exceed 20 MB.";
            return null;
        }

        if (file.Length > 25L * 1024 * 1024)
            return "File size cannot exceed 25 MB.";

        return null;
    }

    private IActionResult? EnsureAuthenticated()
    {
        if (!_userSession.IsAuthenticated)
        {
            return RedirectToAction("Login", "Account");
        }
        if (!_userSession.IsDoctor && !_userSession.IsSuperAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        return null;
    }

    private async Task<IActionResult?> EnsureMenuPermissionAsync(string permission)
    {
        var roleCheck = EnsureAuthenticated();
        if (roleCheck != null) return roleCheck;
        var result = await LoadContentMenuPermissionsAsync();
        if (result.Status == MenuApiStatus.Unauthorized || result.Status == MenuApiStatus.NotAuthenticated)
            return RedirectToAction("Login", "Account");
        if (!result.IsSuccess) return StatusCode(StatusCodes.Status403Forbidden);
        if (!HasRequestedPermission(permission)) return StatusCode(StatusCodes.Status403Forbidden);
        return null;
    }

    private async Task<MenuApiResult> LoadContentMenuPermissionsAsync()
    {
        var result = await _menuApiClient.GetMyMenusAsync(_userSession.GetAccessToken(), HttpContext.RequestAborted);
        if (!result.IsSuccess)
        {
            ViewBag.CanViewContent = ViewBag.CanAddContent = ViewBag.CanEditContent = ViewBag.CanDeleteContent = false;
            return result;
        }
        var (status, menu) = await _menuApiClient.GetMyMenuPermissionsAsync(
            "CONTENT", _userSession.GetAccessToken(), HttpContext.RequestAborted);
        if (status == MenuApiStatus.Unauthorized || status == MenuApiStatus.NotAuthenticated)
        {
            ViewBag.CanViewContent = ViewBag.CanAddContent = ViewBag.CanEditContent = ViewBag.CanDeleteContent = false;
            return MenuApiResult.Unauthorized();
        }
        if (status != MenuApiStatus.Success || menu == null)
        {
            ViewBag.CanViewContent = ViewBag.CanAddContent = ViewBag.CanEditContent = ViewBag.CanDeleteContent = false;
            return MenuApiResult.Forbidden();
        }
        ViewBag.CanViewContent = menu?.CanView == true;
        ViewBag.CanAddContent = menu?.CanAdd == true;
        ViewBag.CanEditContent = menu?.CanEdit == true;
        ViewBag.CanDeleteContent = menu?.CanDelete == true;
        return result;
    }

    private bool HasRequestedPermission(string permission) => permission switch
    {
        "VIEW" => ViewBag.CanViewContent == true,
        "ADD" => ViewBag.CanAddContent == true,
        "EDIT" => ViewBag.CanEditContent == true,
        "DELETE" => ViewBag.CanDeleteContent == true,
        _ => false
    };

    public async Task<IActionResult> Index(string? search, string? contentType, string? status)
    {
        var authCheck = await EnsureMenuPermissionAsync("VIEW");
        if (authCheck != null) return authCheck;

        ViewBag.Search = search;
        ViewBag.ContentType = contentType;
        ViewBag.Status = status;
        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _doctorContentApiClient.GetMyContentsAsync(token, search, contentType, status);
        if (!ok)
        {
            // Fall back to role-scoped list endpoint message is shown; keep page usable.
            ViewBag.ErrorMessage = error ?? "Unable to load content.";
            return View(new List<DoctorContentVM>());
        }
        return View(data ?? new List<DoctorContentVM>());
    }

    public async Task<IActionResult> Details(long id)
    {
        if (_userSession.IsAuthenticated) await LoadContentMenuPermissionsAsync();
        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _doctorContentApiClient.GetByIdAsync(id, token);
        if (!ok || data == null)
        {
            if (error?.Contains("401", StringComparison.OrdinalIgnoreCase) == true)
                return RedirectToAction("Login", "Account");
            TempData["ErrorMessage"] = error ?? "Content not found.";
            return _userSession.IsDoctor || _userSession.IsSuperAdmin
                ? RedirectToAction(nameof(Index))
                : NotFound();
        }

        var (canManage, access, _) = await _doctorContentApiClient.GetAccessAsync(id, token);
        ViewBag.CanManageContent = canManage;
        ViewBag.ContentAccess = canManage ? access : null;
        return View(data);
    }

    [HttpGet]
    public async Task<IActionResult> Access(long id, string? search)
    {
        var authCheck = await EnsureMenuPermissionAsync("EDIT");
        if (authCheck != null) return authCheck;

        var token = _userSession.GetAccessToken();
        var (accessOk, access, accessError) = await _doctorContentApiClient.GetAccessAsync(id, token);
        if (!accessOk || access == null)
        {
            TempData["ErrorMessage"] = accessError ?? "Content not found.";
            return RedirectToAction(nameof(Index));
        }

        var (contentOk, content, _) = await _doctorContentApiClient.GetByIdAsync(id, token);
        var (usersOk, users, usersError) = await _doctorContentApiClient.GetAccessUsersAsync(id, token, search);
        var (rolesOk, roles, rolesError) = await _doctorContentApiClient.GetAccessRolesAsync(id, token);
        var model = new ContentAccessEditVM
        {
            ContentId = id,
            Title = contentOk ? content?.Title ?? string.Empty : string.Empty,
            ContentStatus = contentOk ? content?.ContentStatus ?? string.Empty : string.Empty,
            Visibility = access.Visibility,
            RowVersion = access.RowVersion ?? string.Empty,
            Search = search,
            AuthorizedUsers = access.Users,
            AuthorizedRoles = access.Roles,
            AvailableUsers = usersOk ? users ?? new() : new(),
            AvailableRoles = rolesOk ? roles ?? new() : new()
        };
        if (!usersOk) ViewBag.UserSearchError = usersError;
        if (!rolesOk) ViewBag.RoleListError = rolesError;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveVisibility(long id, string visibility, string rowVersion)
    {
        var authCheck = await EnsureMenuPermissionAsync("EDIT");
        if (authCheck != null) return authCheck;
        var (ok, error) = await _doctorContentApiClient.UpdateVisibilityAsync(
            id, _userSession.GetAccessToken(), visibility, rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok
            ? "Content visibility updated."
            : error ?? "Unable to update visibility.";
        return RedirectToAction(nameof(Access), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAccessUsers(long id, List<int>? userIds)
    {
        var authCheck = await EnsureMenuPermissionAsync("ADD");
        if (authCheck != null) return authCheck;
        if (userIds == null || userIds.Count == 0)
        {
            TempData["ErrorMessage"] = "Select at least one active user.";
            return RedirectToAction(nameof(Access), new { id });
        }
        var (ok, error) = await _doctorContentApiClient.AddAccessUsersAsync(id, _userSession.GetAccessToken(), userIds);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "User access granted." : error ?? "Unable to grant user access.";
        return RedirectToAction(nameof(Access), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAccessUser(long id, int userId)
    {
        var authCheck = await EnsureMenuPermissionAsync("DELETE");
        if (authCheck != null) return authCheck;
        var (ok, error) = await _doctorContentApiClient.RemoveAccessUserAsync(id, userId, _userSession.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "User access removed." : error ?? "Unable to remove user access.";
        return RedirectToAction(nameof(Access), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAccessRoles(long id, List<int>? roleIds)
    {
        var authCheck = await EnsureMenuPermissionAsync("ADD");
        if (authCheck != null) return authCheck;
        if (roleIds == null || roleIds.Count == 0)
        {
            TempData["ErrorMessage"] = "Select at least one active role.";
            return RedirectToAction(nameof(Access), new { id });
        }
        var (ok, error) = await _doctorContentApiClient.AddAccessRolesAsync(id, _userSession.GetAccessToken(), roleIds);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Role access granted." : error ?? "Unable to grant role access.";
        return RedirectToAction(nameof(Access), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAccessRole(long id, int roleId)
    {
        var authCheck = await EnsureMenuPermissionAsync("DELETE");
        if (authCheck != null) return authCheck;
        var (ok, error) = await _doctorContentApiClient.RemoveAccessRoleAsync(id, roleId, _userSession.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Role access removed." : error ?? "Unable to remove role access.";
        return RedirectToAction(nameof(Access), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var authCheck = await EnsureMenuPermissionAsync("ADD");
        if (authCheck != null) return authCheck;
        await LoadCategoriesAsync();
        await LoadBlogCategoriesAsync();
        if (_userSession.IsSuperAdmin) await LoadDoctorsAsync();
        return View(new DoctorContentEditVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(262_144_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> Create(DoctorContentEditVM model)
    {
        var authCheck = await EnsureMenuPermissionAsync("ADD");
        if (authCheck != null) return authCheck;

        try
        {
            var fileValidationError = ValidateUploadFile(model.UploadFile, model.ContentType);
            if (!string.IsNullOrWhiteSpace(fileValidationError))
            {
                ModelState.AddModelError(nameof(model.UploadFile), fileValidationError);
                await LoadCategoriesAsync();
                await LoadBlogCategoriesAsync();
                if (_userSession.IsSuperAdmin) await LoadDoctorsAsync();
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                await LoadCategoriesAsync();
                await LoadBlogCategoriesAsync();
                if (_userSession.IsSuperAdmin) await LoadDoctorsAsync();
                return View(model);
            }

            var token = _userSession.GetAccessToken();
            var (ok, error) = await _doctorContentApiClient.CreateAsync(model, token);
            if (!ok)
            {
                ModelState.AddModelError(string.Empty, error ?? "Upload failed. Please try again.");
                await LoadCategoriesAsync();
                await LoadBlogCategoriesAsync();
                if (_userSession.IsSuperAdmin) await LoadDoctorsAsync();
                return View(model);
            }

            TempData["SuccessMessage"] = IsVideo(model.UploadFile, model.ContentType)
                ? "Video uploaded successfully."
                : "Content created successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (BadHttpRequestException)
        {
            ModelState.AddModelError(nameof(model.UploadFile), "The selected file is too large. Please check the allowed file size.");
            await LoadCategoriesAsync();
            if (_userSession.IsSuperAdmin) await LoadDoctorsAsync();
            return View(model);
        }
        catch (Exception)
        {
            ModelState.AddModelError(string.Empty, "Upload failed. Please try again.");
            await LoadCategoriesAsync();
            if (_userSession.IsSuperAdmin) await LoadDoctorsAsync();
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id)
    {
        var authCheck = await EnsureMenuPermissionAsync("EDIT");
        if (authCheck != null) return authCheck;

        var token = _userSession.GetAccessToken();
        var (canManage, _, accessError) = await _doctorContentApiClient.GetAccessAsync(id, token);
        if (!canManage)
        {
            TempData["ErrorMessage"] = accessError ?? "Content not found.";
            return RedirectToAction(nameof(Index));
        }
        var (ok, data, error) = await _doctorContentApiClient.GetByIdAsync(id, token);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Content not found.";
            return RedirectToAction(nameof(Index));
        }

        var vm = new DoctorContentEditVM
        {
            ContentId = data.ContentId,
            Title = data.Title,
            CategoryId = data.CategoryId,
            Description = data.Description,
            ContentType = data.ContentType,
            Visibility = data.Visibility,
            ContentStatus = data.ContentStatus,
            AllowDownload = data.AllowDownload,
            RowVersion = data.RowVersion,
            ExternalVideoUrl = data.ExternalVideoUrl,
            SortOrder = data.SortOrder,
            ImageAltText = data.ImageAltText
        };
        await LoadCategoriesAsync();
        await LoadBlogCategoriesAsync();

        if (string.Equals(data.ContentType, "Article", StringComparison.OrdinalIgnoreCase))
        {
            var (bOk, blog, _) = await _doctorContentApiClient.GetBlogByContentIdAsync(id, token);
            if (bOk && blog != null)
            {
                vm.BlogCategoryId = blog.BlogCategoryId;
                vm.Summary = blog.Summary;
                vm.SeoTitle = blog.SeoTitle;
                vm.SeoDescription = blog.SeoDescription;
                vm.FeaturedImageAltText = blog.FeaturedImageAltText;
            }
        }
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, DoctorContentEditVM model)
    {
        var authCheck = await EnsureMenuPermissionAsync("EDIT");
        if (authCheck != null) return authCheck;

        if (!ModelState.IsValid)
        {
            model.ContentId = id;
            await LoadCategoriesAsync();
            await LoadBlogCategoriesAsync();
            return View(model);
        }

        var token = _userSession.GetAccessToken();
        var (ok, error) = await _doctorContentApiClient.UpdateAsync(id, model, token);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Failed to update content.");
            model.ContentId = id;
            await LoadCategoriesAsync();
            await LoadBlogCategoriesAsync();
            return View(model);
        }

        // Optional replacement/additional file upload from the edit form.
        if (model.UploadFile is { Length: > 0 })
        {
            var (uploadOk, uploadError) = await _doctorContentApiClient.UploadFileAsync(id, model.UploadFile, token, isPrimary: true);
            if (!uploadOk)
            {
                ModelState.AddModelError(string.Empty, uploadError ?? "Content updated, but file upload failed.");
                model.ContentId = id;
                await LoadCategoriesAsync();
                await LoadBlogCategoriesAsync();
                return View(model);
            }
        }

        TempData["SuccessMessage"] = "Content updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id, string? rowVersion)
    {
        var authCheck = await EnsureMenuPermissionAsync("DELETE");
        if (authCheck != null) return authCheck;

        var (ok, error) = await _doctorContentApiClient.DeleteAsync(id, _userSession.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Content deleted successfully." : (error ?? "Failed to delete content.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(long id, string? rowVersion)
    {
        var authCheck = await EnsureMenuPermissionAsync("EDIT");
        if (authCheck != null) return authCheck;

        var (ok, error) = await _doctorContentApiClient.PublishAsync(id, _userSession.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Content published successfully." : (error ?? "Failed to publish content.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(long id, string? rowVersion)
    {
        var authCheck = await EnsureMenuPermissionAsync("EDIT");
        if (authCheck != null) return authCheck;

        var (ok, error) = await _doctorContentApiClient.UnpublishAsync(id, _userSession.GetAccessToken(), rowVersion);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Content unpublished successfully." : (error ?? "Failed to unpublish content.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(262_144_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> UploadFile(long id, IFormFile? file)
    {
        var authCheck = await EnsureMenuPermissionAsync("ADD");
        if (authCheck != null) return authCheck;

        try
        {
            if (file == null || file.Length == 0)
            {
                TempData["ErrorMessage"] = "Please choose a file to upload.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var fileValidationError = ValidateUploadFile(file, null);
            if (!string.IsNullOrWhiteSpace(fileValidationError))
            {
                TempData["ErrorMessage"] = fileValidationError;
                return RedirectToAction(nameof(Details), new { id });
            }

            var (ok, error) = await _doctorContentApiClient.UploadFileAsync(id, file, _userSession.GetAccessToken());
            if (ok)
            {
                TempData["SuccessMessage"] = IsVideo(file, null) ? "Video uploaded successfully." : "File uploaded successfully.";
            }
            else
            {
                TempData["ErrorMessage"] = error ?? "Video upload failed. Please try again.";
            }
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (BadHttpRequestException)
        {
            TempData["ErrorMessage"] = "The selected file is too large. Please check the allowed file size.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (Exception)
        {
            TempData["ErrorMessage"] = "Upload failed. Please try again.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFile(long id, long fileId)
    {
        var authCheck = await EnsureMenuPermissionAsync("DELETE");
        if (authCheck != null) return authCheck;

        var (ok, error) = await _doctorContentApiClient.DeleteFileAsync(id, fileId, _userSession.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "File deleted successfully." : (error ?? "Failed to delete file.");
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Server-side proxy so the browser never receives the API JWT; the session token stays on the server.</summary>
    [HttpGet]
    public async Task<IActionResult> File(long id, long fileId)
    {
        HttpResponseMessage upstream;
        try
        {
            upstream = await _doctorContentApiClient.OpenFileResponseAsync(
                id, fileId, _userSession.GetAccessToken(), Request.Headers.Range.ToString());
        }
        catch
        {
            return StatusCode(StatusCodes.Status502BadGateway);
        }

        if (upstream.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            upstream.Dispose();
            return RedirectToAction("Login", "Account");
        }
        if (upstream.StatusCode == System.Net.HttpStatusCode.Forbidden)
        {
            upstream.Dispose();
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        if (upstream.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            upstream.Dispose();
            return NotFound();
        }
        if (upstream.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            Response.Headers["Cache-Control"] = "private, no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            CopyHeader(upstream.Content.Headers, "Content-Range");
            CopyHeader(upstream.Content.Headers, "Accept-Ranges");
            upstream.Dispose();
            return StatusCode(StatusCodes.Status416RangeNotSatisfiable);
        }
        if (!upstream.IsSuccessStatusCode && upstream.StatusCode != System.Net.HttpStatusCode.PartialContent)
        {
            var code = (int)upstream.StatusCode;
            upstream.Dispose();
            return StatusCode(code);
        }

        Response.StatusCode = (int)upstream.StatusCode;
        Response.Headers["Cache-Control"] = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        CopyHeader(upstream.Content.Headers, "Content-Disposition");
        CopyHeader(upstream.Content.Headers, "Content-Range");
        CopyHeader(upstream.Content.Headers, "Accept-Ranges");
        CopyHeader(upstream.Content.Headers, "Content-Length");
        var stream = await upstream.Content.ReadAsStreamAsync();
        Response.RegisterForDispose(upstream);
        return new FileStreamResult(stream, upstream.Content.Headers.ContentType?.ToString() ?? "application/octet-stream");
    }

    private void CopyHeader(System.Net.Http.Headers.HttpContentHeaders headers, string name)
    {
        if (headers.TryGetValues(name, out var values)) Response.Headers[name] = values.ToArray();
    }

    private async Task LoadCategoriesAsync()
    {
        var (ok, data, _) = await _doctorContentApiClient.GetCategoriesAsync(_userSession.GetAccessToken());
        ViewBag.Categories = ok ? data ?? new List<ContentCategoryVM>() : new List<ContentCategoryVM>();
    }

    private async Task LoadBlogCategoriesAsync()
    {
        var (ok, data, _) = await _doctorContentApiClient.GetBlogCategoriesAsync();
        ViewBag.BlogCategories = ok ? data ?? new List<MediConnect.UI.Models.Blog.BlogCategoryVM>() : new List<MediConnect.UI.Models.Blog.BlogCategoryVM>();
    }

    private async Task LoadDoctorsAsync()
    {
        var (ok, data, _) = await _doctorApiClient.GetAllAsync(_userSession.GetAccessToken());
        // Only active doctors can own content; expose those for the Super Admin dropdown.
        ViewBag.Doctors = ok ? data?.Where(d => d.IsActive).ToList() ?? new List<DoctorProfileVM>()
            : new List<DoctorProfileVM>();
    }
}


