using System.IO;
using System.Security.Cryptography;
using System.Text;
using MediConnect.API.Models.Authorization;
using MediConnect.API.Models.Content;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Content;
using MediConnect.API.Repositories.Doctor;
using MediConnect.API.ViewModels.Content;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using MediConnect.API.Services.Notifications;

namespace MediConnect.API.Services.Content;

public sealed record PhysicalFileReconciliationCandidate(string StorageKey, long SizeBytes, DateTime LastModifiedUtc);

public class DoctorContentService
{
    private readonly DoctorContentRepository _repository;
    private readonly ContentAccessRepository _contentAccessRepository;
    private readonly UserRoleRepository _userRoleRepository;
    private readonly DoctorProfileRepository _doctorProfileRepository;
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly IConfiguration _configuration;
    private readonly FileMagicValidator _fileMagicValidator;
    private readonly ILogger<DoctorContentService> _logger;
    private readonly NotificationService _notifications;

    public DoctorContentService(
        DoctorContentRepository repository,
        ContentAccessRepository contentAccessRepository,
        UserRoleRepository userRoleRepository,
        DoctorProfileRepository doctorProfileRepository,
        IWebHostEnvironment webHostEnvironment,
        IConfiguration configuration,
        FileMagicValidator fileMagicValidator,
        ILogger<DoctorContentService> logger,
        NotificationService notifications)
    {
        _repository = repository;
        _contentAccessRepository = contentAccessRepository;
        _userRoleRepository = userRoleRepository;
        _doctorProfileRepository = doctorProfileRepository;
        _webHostEnvironment = webHostEnvironment;
        _configuration = configuration;
        _fileMagicValidator = fileMagicValidator;
        _logger = logger;
        _notifications = notifications;
    }

    // ---------- Upload configuration / safety helpers ----------

    public long MaxFileSizeBytes =>
        long.TryParse(_configuration["ContentUpload:MaxFileSizeBytes"], out var v) && v > 0
            ? v
            : 52_428_800L; // 50 MB default

    public string GetStorageRoot()
    {
        var configured = _configuration["ContentUpload:StorageRootPath"];
        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = Path.Combine("App_Data", "content-files");
        }
        return Path.IsPathRooted(configured)
            ? configured
            : Path.GetFullPath(Path.Combine(_webHostEnvironment.ContentRootPath, configured));
    }

    /// <summary>Extension (with dot, lower-case) -> canonical MIME types allowed for that extension.</summary>
    public static readonly Dictionary<string, string[]> AllowedMimeByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new[] { "image/jpeg" },
        [".jpeg"] = new[] { "image/jpeg" },
        [".png"] = new[] { "image/png" },
        [".gif"] = new[] { "image/gif" },
        [".webp"] = new[] { "image/webp" },
        [".mp4"] = new[] { "video/mp4" },
        [".webm"] = new[] { "video/webm" },
        [".mov"] = new[] { "video/quicktime" },
        [".mp3"] = new[] { "audio/mpeg" },
        [".wav"] = new[] { "audio/wav", "audio/x-wav" },
        [".ogg"] = new[] { "audio/ogg", "video/ogg", "application/ogg" },
        [".pdf"] = new[] { "application/pdf" },
        [".txt"] = new[] { "text/plain" },
        [".csv"] = new[] { "text/csv", "application/vnd.ms-excel" },
        [".doc"] = new[] { "application/msword" },
        [".docx"] = new[] { "application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
        [".xls"] = new[] { "application/vnd.ms-excel" },
        [".xlsx"] = new[] { "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
        [".ppt"] = new[] { "application/vnd.ms-powerpoint" },
        [".pptx"] = new[] { "application/vnd.openxmlformats-officedocument.presentationml.presentation" }
    };

    private static bool IsSuperAdmin(List<Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase) && r.IsActive);

    private static bool IsDoctor(List<Role> roles) =>
        roles.Any(r => string.Equals(r.NormalizedRoleName, "DOCTOR", StringComparison.OrdinalIgnoreCase) && r.IsActive);

    private static string? Canonical(string? value, params string[] allowed)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        foreach (var a in allowed)
        {
            if (string.Equals(a, value.Trim(), StringComparison.OrdinalIgnoreCase)) return a;
        }
        return null;
    }

    private static string GenerateSlug(string title)
    {
        var sb = new StringBuilder();
        var lastDash = false;
        foreach (var ch in title.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastDash = false;
            }
            else if (!lastDash && sb.Length > 0)
            {
                sb.Append('-');
                lastDash = true;
            }
        }
        var slug = sb.ToString().Trim('-');
        if (slug.Length > 220) slug = slug[..220].TrimEnd('-');
        return string.IsNullOrWhiteSpace(slug) ? "content" : slug;
    }

    private static string? ValidateThumbnailPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var trimmed = path.Trim();
        if (trimmed.Contains("..") || Path.IsPathRooted(trimmed) || trimmed.Contains("://") || trimmed.Contains('\\') && trimmed.Contains(".."))
        {
            return null;
        }
        // Reject absolute / traversal attempts by treating invalid as omitted.
        if (trimmed.StartsWith("/") || trimmed.StartsWith("\\")) return null;
        return trimmed.Length > 500 ? trimmed[..500] : trimmed;
    }

    /// <summary>
    /// Generates a globally unique slug for a title. Duplicate titles get a
    /// numeric suffix (-2, -3, ...). Soft-deleted rows are included in the
    /// uniqueness check so a slug is never reused while a deleted row holds it.
    /// </summary>
    private async Task<string> GenerateUniqueSlugAsync(string title, long? excludeContentId = null)
    {
        var baseSlug = GenerateSlug(title);
        var slug = baseSlug;
        var suffix = 1;
        while (true)
        {
            var conflict = await _repository.GetConflictingContentIdBySlugAsync(slug, excludeContentId);
            if (conflict == null) return slug;
            suffix++;
            slug = $"{baseSlug}-{suffix}";
            // GenerateSlug leaves room for a suffix so the candidate always changes.
        }
    }

    /// <summary>
    /// Maps SQL Server duplicate-key / constraint violations to a client-safe
    /// message. Returns null when the exception is not a recognizable duplicate
    /// key error so callers can fall back to a generic error.
    /// SQL error 2601 = duplicate key on unique index; 2627 = duplicate key on unique constraint.
    /// No SQL details are exposed to the client.
    /// </summary>
    private static string? MapSqlException(SqlException ex)
    {
        foreach (SqlError error in ex.Errors)
        {
            if (error.Number == 2601 || error.Number == 2627)
            {
                return "A record with the same key already exists.";
            }
            if (error.Number == 547) return "The request conflicts with existing data.";
        }
        return null;
    }

    private async Task<(List<Role> Roles, int? DoctorId)> ResolveCallerAsync(int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        int? doctorId = null;
        if (IsDoctor(roles))
        {
            var profile = await _doctorProfileRepository.GetByUserIdAsync(callerUserId);
            // An inactive Doctor profile must not manage content.
            if (profile != null && profile.IsActive)
            {
                doctorId = profile.DoctorId;
            }
        }
        return (roles, doctorId);
    }

    private static void EnsureCanManage(bool isSuperAdmin, int? ownDoctorId, int contentDoctorId)
    {
        if (isSuperAdmin) return;
        if (ownDoctorId.HasValue && ownDoctorId.Value == contentDoctorId) return;
        throw new UnauthorizedAccessException("You are not allowed to manage this content.");
    }

    private async Task<DoctorContentVM> AttachFilesAsync(DoctorContentVM content)
    {
        var files = await _repository.GetContentFilesAsync(content.ContentId);
        content.Files = files.Select(f => new ContentFileVM
        {
            FileId = f.FileId,
            ContentId = f.ContentId,
            OriginalFileName = f.OriginalFileName,
            FileExtension = f.FileExtension,
            MimeType = f.MimeType,
            FileSizeBytes = f.FileSizeBytes,
            IsPrimary = f.IsPrimary,
            UploadedAt = f.UploadedAt
        }).ToList();
        return content;
    }

    public async Task<List<DoctorContentVM>> GetAllContentsAsync(ContentFilterVM filter, int callerUserId)
    {
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        if (IsSuperAdmin(roles))
        {
            NormalizeFilter(filter);
            return await _repository.GetAllAsync(filter);
        }
        if (IsDoctor(roles))
        {
            if (!ownDoctorId.HasValue) return new List<DoctorContentVM>();
            filter.DoctorId = ownDoctorId.Value;
            NormalizeFilter(filter);
            return await _repository.GetAllAsync(filter);
        }
        throw new UnauthorizedAccessException("Not allowed.");
    }

    public async Task<List<DoctorContentVM>> GetMyContentsAsync(ContentFilterVM filter, int callerUserId)
    {
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        if (!IsDoctor(roles) && !IsSuperAdmin(roles)) throw new UnauthorizedAccessException("Not allowed.");
        if (IsDoctor(roles))
        {
            if (!ownDoctorId.HasValue) return new List<DoctorContentVM>();
            filter.DoctorId = ownDoctorId.Value;
        }
        NormalizeFilter(filter);
        return await _repository.GetAllAsync(filter);
    }

    public async Task<List<DoctorContentVM>> GetByDoctorIdAsync(int doctorId, ContentFilterVM filter, int callerUserId)
    {
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        if (!IsSuperAdmin(roles) && ownDoctorId != doctorId)
        {
            throw new UnauthorizedAccessException("Not allowed.");
        }
        NormalizeFilter(filter);
        return await _repository.GetByDoctorIdAsync(doctorId, filter);
    }

    public async Task<DoctorContentVM?> GetContentByIdAsync(long contentId, int callerUserId)
    {
        var content = await _repository.GetByIdAsync(contentId);
        if (content == null) return null;
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        EnsureCanManage(IsSuperAdmin(roles), ownDoctorId, content.DoctorId);
        return await AttachFilesAsync(content);
    }

    /// <summary>Returns published content to a caller authorized by its visibility policy.</summary>
    public async Task<DoctorContentVM?> GetContentForViewerAsync(long contentId, int? callerUserId, bool allowManagerAccess = true)
    {
        var content = await _repository.GetByIdAsync(contentId);
        if (content == null) return null;

        var caller = await ResolveAccessCallerAsync(callerUserId);
        if (allowManagerAccess && CanManageContent(content.DoctorId, caller))
        {
            return await AttachFilesAsync(content);
        }

        if (!string.Equals(content.ContentStatus, "Published", StringComparison.OrdinalIgnoreCase)) return null;
        if (!await CanViewByVisibilityAsync(content, callerUserId, caller.IsActive)) return null;
        return await AttachFilesAsync(content);
    }

    public async Task<bool> IsContentManagerAsync(long contentId, int callerUserId)
    {
        var content = await _repository.GetByIdAsync(contentId);
        if (content == null) return false;
        var caller = await ResolveAccessCallerAsync(callerUserId);
        return CanManageContent(content.DoctorId, caller);
    }

    public async Task<ContentAccessVM?> GetContentAccessAsync(long contentId, int callerUserId)
    {
        var content = await RequireAccessManagerAsync(contentId, callerUserId);
        var users = await _contentAccessRepository.GetAssignedUsersAsync(contentId);
        var roles = await _contentAccessRepository.GetAssignedRolesAsync(contentId);
        return new ContentAccessVM
        {
            ContentId = contentId,
            Visibility = content.Visibility,
            RowVersion = content.RowVersion,
            Users = users.Select(user => new ContentAccessUserVM
            {
                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                IsActive = user.IsActive,
                CanView = user.CanView,
                CanDownload = user.CanDownload
            }).ToList(),
            Roles = roles.Select(role => new ContentAccessRoleVM
            {
                RoleId = role.RoleId,
                RoleName = role.RoleName,
                IsActive = role.IsActive,
                CanView = role.CanView,
                CanDownload = role.CanDownload
            }).ToList()
        };
    }

    public async Task<List<ContentAccessUserOptionVM>> SearchContentAccessUsersAsync(long contentId, int callerUserId, string? search)
    {
        await RequireAccessManagerAsync(contentId, callerUserId);
        return (await _contentAccessRepository.SearchActiveUsersAsync(search))
            .Select(user => new ContentAccessUserOptionVM
            {
                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email
            }).ToList();
    }

    public async Task<List<ContentAccessRoleOptionVM>> GetContentAccessRolesAsync(long contentId, int callerUserId)
    {
        await RequireAccessManagerAsync(contentId, callerUserId);
        return (await _contentAccessRepository.GetActiveRolesAsync())
            .Select(role => new ContentAccessRoleOptionVM { RoleId = role.RoleId, RoleName = role.RoleName })
            .ToList();
    }

    public async Task<bool> UpdateContentVisibilityAsync(long contentId, int callerUserId, string visibility, string? rowVersionBase64)
    {
        var content = await RequireAccessManagerAsync(contentId, callerUserId);
        var canonical = Canonical(visibility, "Public", "Authenticated", "Private", "SelectedUser", "SelectedRole");
        if (canonical == null) throw new ArgumentException("Invalid visibility value.");
        var rowVersion = DecodeRowVersion(rowVersionBase64);
        return await _contentAccessRepository.UpdateVisibilityAsync(contentId, canonical, callerUserId, rowVersion);
    }

    public async Task AddContentAccessUsersAsync(long contentId, int callerUserId, IReadOnlyCollection<int> userIds)
    {
        var content = await RequireAccessManagerAsync(contentId, callerUserId);
        if (content.Visibility != "SelectedUser") throw new InvalidOperationException("Visibility must be SelectedUser before adding user grants.");
        ValidateAssignmentIds(userIds);
        foreach (var userId in userIds)
        {
            if (!await _contentAccessRepository.IsActiveUserAsync(userId)) throw new ContentAccessNotFoundException();
        }
        await _contentAccessRepository.AddUserAssignmentsAsync(contentId, userIds, callerUserId);
        await _notifications.ContentAccessGrantedAsync(contentId, userIds);
    }

    public async Task AddContentAccessRolesAsync(long contentId, int callerUserId, IReadOnlyCollection<int> roleIds)
    {
        var content = await RequireAccessManagerAsync(contentId, callerUserId);
        if (content.Visibility != "SelectedRole") throw new InvalidOperationException("Visibility must be SelectedRole before adding role grants.");
        ValidateAssignmentIds(roleIds);
        foreach (var roleId in roleIds)
        {
            if (!await _contentAccessRepository.IsActiveRoleAsync(roleId)) throw new ContentAccessNotFoundException();
        }
        await _contentAccessRepository.AddRoleAssignmentsAsync(contentId, roleIds);
        await _notifications.ContentRoleAccessGrantedAsync(contentId, roleIds);
    }

    public async Task<bool> RemoveContentAccessUserAsync(long contentId, int callerUserId, int userId)
    {
        await RequireAccessManagerAsync(contentId, callerUserId);
        return await _contentAccessRepository.RemoveUserAssignmentAsync(contentId, userId);
    }

    public async Task<bool> RemoveContentAccessRoleAsync(long contentId, int callerUserId, int roleId)
    {
        await RequireAccessManagerAsync(contentId, callerUserId);
        return await _contentAccessRepository.RemoveRoleAssignmentAsync(contentId, roleId);
    }

    public async Task<List<ContentCategoryVM>> GetCategoriesAsync()
    {
        return await _repository.GetCategoriesAsync();
    }

    public async Task<(bool Success, string Message, DoctorContentVM? Data)> CreateContentAsync(
        CreateDoctorContentVM request, int callerUserId, IFormFile? file)
    {
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        var isSuperAdmin = IsSuperAdmin(roles);
        if (!isSuperAdmin && !IsDoctor(roles))
        {
            return (false, "Only Doctor or Super Admin can create content.", null);
        }

        int doctorId;
        if (isSuperAdmin)
        {
            if (!request.DoctorId.HasValue || request.DoctorId.Value <= 0)
            {
                return (false, "DoctorId is required when Super Admin creates content.", null);
            }
            var doctor = await _doctorProfileRepository.GetByIdAsync(request.DoctorId.Value);
            if (doctor == null) return (false, "Doctor not found.", null);
            if (!doctor.IsActive) return (false, "The selected doctor is inactive and cannot own content.", null);
            doctorId = doctor.DoctorId;
        }
        else
        {
            // Both missing and inactive profiles have no authorized content owner.
            // Keep the response generic to avoid disclosing profile state.
            if (!ownDoctorId.HasValue) return (false, "Not allowed.", null);
            doctorId = ownDoctorId.Value;
        }

        var contentType = Canonical(request.ContentType, "Article", "Document", "Image", "Audio", "Video");
        var visibility = Canonical(request.Visibility, "Private", "Authenticated", "Public", "SelectedUser", "SelectedRole");
        var status = Canonical(request.ContentStatus, "Draft", "Pending", "Published", "Archived") ?? "Draft";
        if (contentType == null) return (false, "Invalid ContentType. Allowed: Article, Document, Image, Audio, Video.", null);
        if (visibility == null) return (false, "Invalid Visibility.", null);
        var title = request.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title)) return (false, "Title is required.", null);
        if (request.CategoryId.HasValue && !await _repository.CategoryExistsActiveAsync(request.CategoryId.Value))
        {
            return (false, "Category not found or inactive.", null);
        }

        var entity = new ContentItem
        {
            DoctorId = doctorId,
            CategoryId = request.CategoryId,
            Title = title,
            Slug = await GenerateUniqueSlugAsync(title),
            Description = request.Description,
            ContentType = contentType,
            Visibility = visibility,
            ContentStatus = status,
            ThumbnailPath = ValidateThumbnailPath(request.ThumbnailPath),
            AllowDownload = request.AllowDownload,
            PublishedAt = status == "Published" ? DateTime.UtcNow : null,
            CreatedBy = callerUserId
        };

        ContentFile? fileMeta = null;
        string? physicalPath = null;
        if (file is { Length: > 0 })
        {
            var saved = await SaveUploadAsync(file, doctorId, callerUserId, isPrimary: true);
            if (!saved.Success) return (false, saved.Message!, null);
            fileMeta = saved.File;
            physicalPath = saved.PhysicalPath;
        }

        try
        {
            long id;
            if (fileMeta != null)
            {
                id = await _repository.CreateWithFileAsync(entity, fileMeta);
            }
            else
            {
                id = await _repository.CreateAsync(entity);
            }
            var created = await _repository.GetByIdAsync(id);
            if (created != null) await AttachFilesAsync(created);
            if (status == "Published") await _notifications.ContentPublishedAsync(id);
            return (true, "Content created successfully.", created);
        }
        catch (SqlException ex) when (MapSqlException(ex) is { } sqlMessage)
        {
            if (physicalPath != null) TryDeletePhysical(physicalPath);
            return (false, sqlMessage, null);
        }
        catch
        {
            if (physicalPath != null) TryDeletePhysical(physicalPath);
            throw;
        }
    }

    public async Task<(bool Success, string Message)> UpdateContentAsync(long contentId, UpdateDoctorContentVM request, int callerUserId)
    {
        var existing = await _repository.GetByIdAsync(contentId);
        if (existing == null) return (false, "Content not found.");
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        try { EnsureCanManage(IsSuperAdmin(roles), ownDoctorId, existing.DoctorId); }
        catch (UnauthorizedAccessException) { return (false, "Not allowed."); }

        var contentType = Canonical(request.ContentType, "Article", "Document", "Image", "Audio", "Video");
        var visibility = Canonical(request.Visibility, "Private", "Authenticated", "Public", "SelectedUser", "SelectedRole");
        if (contentType == null) return (false, "Invalid ContentType.");
        if (visibility == null) return (false, "Invalid Visibility.");
        var title = request.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title)) return (false, "Title is required.");
        if (request.CategoryId.HasValue && !await _repository.CategoryExistsActiveAsync(request.CategoryId.Value))
        {
            return (false, "Category not found or inactive.");
        }

        // RowVersion is mandatory for update operations.
        if (string.IsNullOrWhiteSpace(request.RowVersion))
        {
            return (false, "RowVersion is required for update.");
        }
        byte[] rowVersion;
        try { rowVersion = Convert.FromBase64String(request.RowVersion); }
        catch { return (false, "Invalid RowVersion."); }
        if (rowVersion.Length != 8) return (false, "Invalid RowVersion.");

        string? slug;
        if (!string.IsNullOrWhiteSpace(request.Slug))
        {
            var requestedSlug = request.Slug.Trim();
            if (!string.Equals(requestedSlug, existing.Slug, StringComparison.OrdinalIgnoreCase))
            {
                var conflict = await _repository.GetConflictingContentIdBySlugAsync(requestedSlug, contentId);
                if (conflict != null) return (false, "A content with the same slug already exists.");
                slug = requestedSlug;
            }
            else
            {
                slug = existing.Slug;
            }
        }
        else
        {
            slug = existing.Slug;
        }

        // Preserve existing ThumbnailPath when the update request omits it.
        var thumbnailPath = string.IsNullOrWhiteSpace(request.ThumbnailPath)
            ? existing.ThumbnailPath
            : ValidateThumbnailPath(request.ThumbnailPath);

        var updated = new ContentItem
        {
            ContentId = contentId,
            Title = title,
            Slug = slug,
            CategoryId = request.CategoryId,
            Description = request.Description,
            ContentType = contentType,
            Visibility = visibility,
            ThumbnailPath = thumbnailPath,
            AllowDownload = request.AllowDownload,
            ModifiedBy = callerUserId
        };

        try
        {
            var ok = await _repository.UpdateAsync(updated, rowVersion);
            if (!ok)
            {
                var stillExists = await _repository.GetByIdAsync(contentId);
                return stillExists == null
                    ? (false, "Content not found.")
                    : (false, "Content was modified by another user. Please reload and try again.");
            }
            return (true, "Content updated successfully.");
        }
        catch (SqlException ex) when (MapSqlException(ex) is { } sqlMessage)
        {
            return (false, sqlMessage);
        }
    }

    public async Task<(bool Success, string Message)> DeleteContentAsync(long contentId, int callerUserId, string? rowVersionBase64)
    {
        var existing = await _repository.GetByIdAsync(contentId);
        if (existing == null) return (false, "Content not found.");
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        try { EnsureCanManage(IsSuperAdmin(roles), ownDoctorId, existing.DoctorId); }
        catch (UnauthorizedAccessException) { return (false, "Not allowed."); }

        byte[] rowVersion;
        if (string.IsNullOrWhiteSpace(rowVersionBase64))
        {
            return (false, "RowVersion is required for delete.");
        }
        try { rowVersion = Convert.FromBase64String(rowVersionBase64); }
        catch { return (false, "Invalid RowVersion."); }
        if (rowVersion.Length != 8) return (false, "Invalid RowVersion.");

        var files = await _repository.GetContentFilesAsync(contentId);
        try
        {
            var ok = await _repository.DeleteAsync(contentId, callerUserId, rowVersion);
            if (!ok)
            {
                var stillExists = await _repository.GetByIdAsync(contentId);
                return stillExists == null
                    ? (false, "Content not found.")
                    : (false, "Content was modified by another user. Please reload and try again.");
            }

            foreach (var f in files)
            {
                await TryDeletePhysicalByStorageKeyAsync(f.StorageKey);
            }
            return (true, "Content deleted successfully.");
        }
        catch (SqlException ex) when (MapSqlException(ex) is { } sqlMessage)
        {
            return (false, sqlMessage);
        }
    }

    public async Task<(bool Success, string Message)> PublishContentAsync(long contentId, int callerUserId, string? rowVersionBase64)
    {
        return await ChangeStatusAsync(contentId, callerUserId, rowVersionBase64, publish: true);
    }

    public async Task<(bool Success, string Message)> UnpublishContentAsync(long contentId, int callerUserId, string? rowVersionBase64)
    {
        return await ChangeStatusAsync(contentId, callerUserId, rowVersionBase64, publish: false);
    }

    private async Task<(bool Success, string Message)> ChangeStatusAsync(long contentId, int callerUserId, string? rowVersionBase64, bool publish)
    {
        var existing = await _repository.GetByIdAsync(contentId);
        if (existing == null) return (false, "Content not found.");
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        try { EnsureCanManage(IsSuperAdmin(roles), ownDoctorId, existing.DoctorId); }
        catch (UnauthorizedAccessException) { return (false, "Not allowed."); }

        byte[] rowVersion;
        if (string.IsNullOrWhiteSpace(rowVersionBase64))
        {
            return (false, "RowVersion is required for publish/unpublish.");
        }
        try { rowVersion = Convert.FromBase64String(rowVersionBase64); }
        catch { return (false, "Invalid RowVersion."); }
        if (rowVersion.Length != 8) return (false, "Invalid RowVersion.");

        try
        {
            var ok = publish
                ? await _repository.PublishAsync(contentId, callerUserId, rowVersion)
                : await _repository.UnpublishAsync(contentId, callerUserId, rowVersion);
            if (!ok)
            {
                var stillExists = await _repository.GetByIdAsync(contentId);
                return stillExists == null
                    ? (false, "Content not found.")
                    : (false, "Content was modified by another user. Please reload and try again.");
            }
            if (publish) await _notifications.ContentPublishedAsync(contentId);
            return (true, publish ? "Content published successfully." : "Content unpublished successfully.");
        }
        catch (SqlException ex) when (MapSqlException(ex) is { } sqlMessage)
        {
            return (false, sqlMessage);
        }
    }

    public async Task<(bool Success, string Message, ContentFile? File)> AddFileAsync(long contentId, IFormFile file, int callerUserId, bool isPrimary)
    {
        var existing = await _repository.GetByIdAsync(contentId);
        if (existing == null) return (false, "Content not found.", null);
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        try { EnsureCanManage(IsSuperAdmin(roles), ownDoctorId, existing.DoctorId); }
        catch (UnauthorizedAccessException) { return (false, "Not allowed.", null); }

        var saved = await SaveUploadAsync(file, existing.DoctorId, callerUserId, isPrimary);
        if (!saved.Success) return (false, saved.Message!, null);

        try
        {
            saved.File!.ContentId = contentId;
            // Insert as non-primary first. The primary flag is then set transactionally
            // (unset all others, set this one) so there is never more than one primary file.
            saved.File.IsPrimary = false;
            var fileId = await _repository.AddContentFileAsync(saved.File, isPrimary);
            saved.File.FileId = fileId;
            if (isPrimary)
            {
                saved.File.IsPrimary = true;
            }
            return (true, "File uploaded successfully.", saved.File);
        }
        catch
        {
            if (saved.File != null) await TryDeletePhysicalByStorageKeyAsync(saved.File.StorageKey);
            throw;
        }
    }

    public async Task<(bool Success, string Message)> DeleteFileAsync(long contentId, long fileId, int callerUserId)
    {
        var existing = await _repository.GetByIdAsync(contentId);
        if (existing == null) return (false, "Content not found.");
        var (roles, ownDoctorId) = await ResolveCallerAsync(callerUserId);
        try { EnsureCanManage(IsSuperAdmin(roles), ownDoctorId, existing.DoctorId); }
        catch (UnauthorizedAccessException) { return (false, "Not allowed."); }

        var file = await _repository.GetContentFileAsync(contentId, fileId);
        if (file == null) return (false, "File not found.");

        var ok = await _repository.DeleteContentFileAsync(contentId, fileId);
        if (ok) await TryDeletePhysicalByStorageKeyAsync(file.StorageKey);
        return ok ? (true, "File deleted successfully.") : (false, "File not found.");
    }

    public async Task<(ContentFile? File, string? PhysicalPath)> GetAccessibleFileAsync(
        long contentId, long fileId, int? callerUserId, bool allowManagerAccess = true)
    {
        var existing = await _repository.GetByIdAsync(contentId);
        if (existing == null) return (null, null);

        var caller = await ResolveAccessCallerAsync(callerUserId);
        if (!allowManagerAccess || !CanManageContent(existing.DoctorId, caller))
        {
            if (!string.Equals(existing.ContentStatus, "Published", StringComparison.OrdinalIgnoreCase)) return (null, null);
            if (!await CanViewByVisibilityAsync(existing, callerUserId, caller.IsActive)) return (null, null);
        }

        var file = await _repository.GetContentFileAsync(contentId, fileId);
        if (file == null) return (null, null);
        var physical = ResolvePhysicalPath(file.StorageKey);
        if (physical == null || !File.Exists(physical)) return (file, null);
        return (file, physical);
    }

    private async Task<(bool IsActive, List<Role> Roles, int? DoctorId)> ResolveAccessCallerAsync(int? callerUserId)
    {
        if (!callerUserId.HasValue || callerUserId.Value <= 0
            || !await _userRoleRepository.UserExistsAsync(callerUserId.Value))
        {
            return (false, new List<Role>(), null);
        }

        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId.Value);
        int? doctorId = null;
        if (IsDoctor(roles))
        {
            var profile = await _doctorProfileRepository.GetByUserIdAsync(callerUserId.Value);
            if (profile?.IsActive == true) doctorId = profile.DoctorId;
        }
        return (true, roles, doctorId);
    }

    private static bool CanManageContent(int contentDoctorId, (bool IsActive, List<Role> Roles, int? DoctorId) caller)
    {
        if (!caller.IsActive) return false;
        if (IsSuperAdmin(caller.Roles)) return true;
        return IsDoctor(caller.Roles) && caller.DoctorId == contentDoctorId;
    }

    private async Task<bool> CanViewByVisibilityAsync(DoctorContentVM content, int? callerUserId, bool callerIsActive)
    {
        if (string.Equals(content.Visibility, "Public", StringComparison.OrdinalIgnoreCase)) return true;

        if (string.Equals(content.Visibility, "Authenticated", StringComparison.OrdinalIgnoreCase))
        {
            if (!callerUserId.HasValue) throw new ContentAuthenticationRequiredException();
            return callerIsActive;
        }

        if (!callerUserId.HasValue || !callerIsActive) return false;
        if (string.Equals(content.Visibility, "SelectedUser", StringComparison.OrdinalIgnoreCase))
        {
            return await _contentAccessRepository.HasUserGrantAsync(content.ContentId, callerUserId.Value);
        }
        if (string.Equals(content.Visibility, "SelectedRole", StringComparison.OrdinalIgnoreCase))
        {
            return await _contentAccessRepository.HasActiveRoleGrantAsync(content.ContentId, callerUserId.Value);
        }
        return false;
    }

    private async Task<DoctorContentVM> RequireAccessManagerAsync(long contentId, int callerUserId)
    {
        var content = await _repository.GetByIdAsync(contentId);
        if (content == null) throw new ContentAccessNotFoundException();
        var caller = await ResolveAccessCallerAsync(callerUserId);
        if (!CanManageContent(content.DoctorId, caller)) throw new ContentAccessNotFoundException();
        return content;
    }

    private static byte[] DecodeRowVersion(string? rowVersionBase64)
    {
        if (string.IsNullOrWhiteSpace(rowVersionBase64)) throw new ArgumentException("RowVersion is required.");
        byte[] rowVersion;
        try { rowVersion = Convert.FromBase64String(rowVersionBase64); }
        catch (FormatException) { throw new ArgumentException("Invalid RowVersion."); }
        if (rowVersion.Length != 8) throw new ArgumentException("Invalid RowVersion.");
        return rowVersion;
    }

    private static void ValidateAssignmentIds(IReadOnlyCollection<int> ids)
    {
        if (ids.Count == 0 || ids.Count > 100 || ids.Any(id => id <= 0))
            throw new ArgumentException("Select between 1 and 100 valid assignments.");
        if (ids.Distinct().Count() != ids.Count)
            throw new ArgumentException("Duplicate assignments are not allowed.");
    }

    public string? ResolvePhysicalPath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey)) return null;
        var root = Path.GetFullPath(GetStorageRoot());
        var full = Path.GetFullPath(Path.Combine(root, storageKey));
        var relative = Path.GetRelativePath(root, full);
        if (Path.IsPathRooted(relative) || relative == ".."
            || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal)
            || HasReparsePointInPath(root, full)) return null;
        return full;
    }

    private static bool HasReparsePointInPath(string root, string target)
    {
        try
        {
            if (Directory.Exists(root) && (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) return true;
            var current = root;
            var relative = Path.GetRelativePath(root, target);
            foreach (var segment in relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, segment);
                if ((File.Exists(current) || Directory.Exists(current))
                    && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return true;
            }
            return false;
        }
        catch { return true; }
    }

    /// <summary>
    /// Reports old physical files that have no active database reference. This is
    /// diagnostic only: it never deletes or moves files. Callers must be active
    /// Super Admins, and a grace period avoids reporting current upload temp files.
    /// </summary>
    public async Task<List<PhysicalFileReconciliationCandidate>> FindOrphanedPhysicalFilesAsync(int callerUserId)
    {
        var (roles, _) = await ResolveCallerAsync(callerUserId);
        if (!IsSuperAdmin(roles)) throw new UnauthorizedAccessException();

        var root = Path.GetFullPath(GetStorageRoot());
        if (!Directory.Exists(root)) return new();
        var activeKeys = await _repository.GetActiveLocalStorageKeysAsync();
        var cutoff = DateTime.UtcNow.AddHours(-24);
        var candidates = new List<PhysicalFileReconciliationCandidate>();
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(root);
        while (pendingDirectories.Count > 0)
        {
            var directory = pendingDirectories.Pop();
            IEnumerable<string> entries;
            try { entries = Directory.EnumerateFileSystemEntries(directory).ToArray(); }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not inspect a directory during storage reconciliation.");
                continue;
            }
            foreach (var entry in entries)
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(entry); }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not inspect a storage entry during reconciliation.");
                    continue;
                }
                if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    pendingDirectories.Push(entry);
                    continue;
                }
                var info = new FileInfo(entry);
                if (info.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || info.LastWriteTimeUtc > cutoff) continue;
                var fullPath = Path.GetFullPath(entry);
                var relative = Path.GetRelativePath(root, fullPath);
                if (Path.IsPathRooted(relative) || relative == ".."
                    || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                    || relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal)) continue;
                var key = relative.Replace('\\', '/');
                if (!activeKeys.Contains(key))
                    candidates.Add(new PhysicalFileReconciliationCandidate(key, info.Length, info.LastWriteTimeUtc));
            }
        }
        return candidates;
    }

    private async Task TryDeletePhysicalByStorageKeyAsync(string storageKey)
    {
        var path = ResolvePhysicalPath(storageKey);
        if (path == null) return;
        try
        {
            // Guard against shared/corrupt keys and ambiguous transaction outcomes.
            if (await _repository.IsStorageKeyReferencedByActiveRecordAsync(storageKey))
            {
                _logger.LogWarning("Skipped physical deletion because storage key {StorageKey} remains referenced by active content.", storageKey);
                return;
            }
            TryDeletePhysical(path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not verify references before deleting storage key {StorageKey}; file was retained.", storageKey);
        }
    }

    private void TryDeletePhysical(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            // Log cleanup failures so operators can reconcile orphaned files; never throw.
            _logger.LogWarning(ex, "Failed to delete physical file {Path}.", path);
        }
    }

    private async Task<(bool Success, string? Message, ContentFile? File, string? PhysicalPath)> SaveUploadAsync(
        IFormFile file, int doctorId, int uploadedBy, bool isPrimary)
    {
        if (file == null || file.Length == 0)
        {
            return (false, "File is empty.", null, null);
        }
        if (file.Length > MaxFileSizeBytes)
        {
            return (false, $"File exceeds maximum size of {MaxFileSizeBytes / (1024 * 1024)} MB.", null, null);
        }

        // Never trust the client filename/mime alone — validate extension + declared mime against allowlist,
        // then confirm the real file signature (magic bytes).
        var originalName = Path.GetFileName(file.FileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(originalName))
        {
            originalName = "upload";
        }
        var extension = Path.GetExtension(originalName)?.ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(extension) || !AllowedMimeByExtension.TryGetValue(extension, out var allowedMimes))
        {
            return (false, "File type is not allowed.", null, null);
        }
        var declaredMime = (file.ContentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        if (!allowedMimes.Contains(declaredMime, StringComparer.OrdinalIgnoreCase))
        {
            return (false, "File type (MIME) is not allowed for this extension.", null, null);
        }
        // Block executable / active content extensions outright.
        string[] blocked = { ".exe", ".dll", ".bat", ".cmd", ".sh", ".com", ".msi", ".html", ".htm", ".js", ".svg", ".php", ".aspx" };
        if (blocked.Contains(extension)) return (false, "File type is not allowed.", null, null);

        var sanitizedOriginal = SanitizeOriginalFileName(originalName);
        var storedFileName = Guid.NewGuid().ToString("N") + extension;
        var storageKey = Path.Combine(doctorId.ToString(), DateTime.UtcNow.ToString("yyyy"), DateTime.UtcNow.ToString("MM"), storedFileName)
            .Replace('\\', '/');
        var root = GetStorageRoot();
        var physicalPath = ResolvePhysicalPath(storageKey);
        if (physicalPath == null)
        {
            return (false, "Invalid storage path.", null, null);
        }

        var tempPath = physicalPath + ".tmp";
        var promoted = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!);

            string checksum;
            string detectedMime;
            await using (var source = file.OpenReadStream())
            {
                // Magic-byte validation: the real file signature is authoritative; never trust extension/MIME alone.
                detectedMime = _fileMagicValidator.Validate(source, extension, declaredMime)
                    ?? throw new InvalidOperationException("File signature is invalid or does not match the file type.");

                using var sha = SHA256.Create();
                var hash = await sha.ComputeHashAsync(source);
                checksum = Convert.ToHexString(hash).ToLowerInvariant();
                source.Position = 0;
                await using var dest = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await source.CopyToAsync(dest);
            }

            // Atomically promote the temp file to its final location.
            File.Move(tempPath, physicalPath, overwrite: true);
            promoted = true;

            var meta = new ContentFile
            {
                OriginalFileName = sanitizedOriginal,
                StoredFileName = storedFileName,
                StorageProvider = "Local",
                StorageKey = storageKey,
                FileExtension = extension,
                MimeType = detectedMime,
                FileSizeBytes = file.Length,
                FileChecksum = checksum,
                IsPrimary = isPrimary,
                UploadedBy = uploadedBy
            };
            return (true, null, meta, physicalPath);
        }
        catch (InvalidOperationException ex)
        {
            // Remove partial temp file after any failure.
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            if (promoted) TryDeletePhysical(physicalPath);
            _logger.LogInformation(ex, "Rejected upload because the file signature did not match.");
            return (false, "File signature does not match the supported file type.", null, null);
        }
        catch (Exception ex)
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            if (promoted) TryDeletePhysical(physicalPath);
            _logger.LogError(ex, "Failed while storing an uploaded content file.");
            return (false, "Unable to store the uploaded file.", null, null);
        }
    }

    private static string SanitizeOriginalFileName(string name)
    {
        var clean = Path.GetFileName(name)
            .Where(ch => !char.IsControl(ch) && ch != '"' && ch != '<' && ch != '>' && ch != '|' && ch != '?' && ch != '*')
            .ToArray();
        var result = new string(clean).Trim();
        if (string.IsNullOrWhiteSpace(result)) result = "upload";
        return result.Length > 255 ? result[..255] : result;
    }

    private static void NormalizeFilter(ContentFilterVM filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.ContentType))
        {
            filter.ContentType = Canonical(filter.ContentType, "Article", "Document", "Image", "Audio", "Video") ?? filter.ContentType.Trim();
        }
        if (!string.IsNullOrWhiteSpace(filter.ContentStatus))
        {
            filter.ContentStatus = Canonical(filter.ContentStatus, "Draft", "Pending", "Published", "Archived") ?? filter.ContentStatus.Trim();
        }
        filter.Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
    }
}
