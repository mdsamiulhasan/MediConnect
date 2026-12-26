using MediConnect.API.Services.Content;
using MediConnect.API.Services.Authorization;
using MediConnect.API.Filters;
using MediConnect.API.ViewModels.Content;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

public class PublishContentVM
{
    public string? RowVersion { get; set; }
}

[ApiController]
[Route("api/doctor-contents")]
[Authorize]
public class DoctorContentsController : ControllerBase
{
    private readonly DoctorContentService _doctorContentService;
    private readonly MenuAuthorizationService _menuAuthorizationService;

    public DoctorContentsController(DoctorContentService doctorContentService, MenuAuthorizationService menuAuthorizationService)
    {
        _doctorContentService = doctorContentService;
        _menuAuthorizationService = menuAuthorizationService;
    }

    private int GetCallerUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId) || userId <= 0)
        {
            throw new UnauthorizedAccessException("Invalid user context.");
        }
        return userId;
    }

    private int? GetOptionalCallerUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var userId) && userId > 0 ? userId : null;
    }

    [HttpGet]
    [RequireMenuPermission("VIEW", "CONTENT")]
    public async Task<IActionResult> GetAll([FromQuery] ContentFilterVM filter)
    {
        try
        {
            var list = await _doctorContentService.GetAllContentsAsync(filter, GetCallerUserId());
            return Ok(list);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("categories")]
    [RequireMenuPermission("VIEW", "CONTENT")]
    public async Task<IActionResult> GetCategories()
    {
        var categories = await _doctorContentService.GetCategoriesAsync();
        return Ok(categories);
    }

    /// <summary>Read-only orphan report. No files are deleted by this endpoint.</summary>
    [HttpGet("storage/orphan-candidates")]
    public async Task<IActionResult> GetOrphanCandidates()
    {
        try
        {
            var candidates = await _doctorContentService.FindOrphanedPhysicalFilesAsync(GetCallerUserId());
            return Ok(candidates);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("public-gallery")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublicGallery([FromQuery] string? type)
    {
        var imageTask = string.IsNullOrWhiteSpace(type) || string.Equals(type, "Image", StringComparison.OrdinalIgnoreCase)
            ? _doctorContentService.GetPublicGalleryAsync("Image")
            : Task.FromResult(new List<DoctorContentVM>());

        var videoTask = string.IsNullOrWhiteSpace(type) || string.Equals(type, "Video", StringComparison.OrdinalIgnoreCase)
            ? _doctorContentService.GetPublicGalleryAsync("Video")
            : Task.FromResult(new List<DoctorContentVM>());

        await Task.WhenAll(imageTask, videoTask);

        return Ok(new
        {
            photos = imageTask.Result,
            videos = videoTask.Result
        });
    }

    [HttpGet("my-contents")]
    [RequireMenuPermission("VIEW", "CONTENT")]
    public async Task<IActionResult> GetMyContents([FromQuery] ContentFilterVM filter)
    {
        try
        {
            var list = await _doctorContentService.GetMyContentsAsync(filter, GetCallerUserId());
            return Ok(list);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("doctor/{doctorId:int}")]
    [RequireMenuPermission("VIEW", "CONTENT")]
    public async Task<IActionResult> GetByDoctor(int doctorId, [FromQuery] ContentFilterVM filter)
    {
        try
        {
            var list = await _doctorContentService.GetByDoctorIdAsync(doctorId, filter, GetCallerUserId());
            return Ok(list);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:long}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(long id)
    {
        try
        {
            var callerId = GetOptionalCallerUserId();
            var isManager = callerId.HasValue && await _doctorContentService.IsContentManagerAsync(id, callerId.Value);
            var allowManagerAccess = !isManager || await _menuAuthorizationService.HasMenuPermissionAsync(callerId!.Value, "CONTENT", "VIEW");
            var content = await _doctorContentService.GetContentForViewerAsync(id, callerId, allowManagerAccess);
            if (content == null) return NotFound(new { message = "Content not found." });
            return Ok(content);
        }
        catch (ContentAuthenticationRequiredException) { return Challenge(); }
    }

    [HttpPost]
    [RequireMenuPermission("ADD", "CONTENT")]
    [RequestSizeLimit(262_144_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> Create([FromForm] CreateDoctorContentVM request, IFormFile? file)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var result = await _doctorContentService.CreateContentAsync(request, GetCallerUserId(), file);
            if (!result.Success)
            {
                if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
                {
                    return NotFound(new { message = result.Message });
                }
                if (result.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
                {
                    return Conflict(new { message = result.Message });
                }
                if (result.Message.Contains("not allowed", StringComparison.OrdinalIgnoreCase)
                    || result.Message.Contains("Only Doctor", StringComparison.OrdinalIgnoreCase)
                    || result.Message.StartsWith("Not allowed"))
                {
                    return Forbid();
                }
                return BadRequest(new { message = result.Message });
            }
            return StatusCode(StatusCodes.Status201Created, result.Data);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("{id:long}")]
    [RequireMenuPermission("EDIT", "CONTENT")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateDoctorContentVM request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var result = await _doctorContentService.UpdateContentAsync(id, request, GetCallerUserId());
            if (!result.Success)
            {
                if (result.Message == "Content not found.") return NotFound(new { message = result.Message });
                if (result.Message.Contains("modified by another user")
                    || result.Message.Contains("RowVersion is required")
                    || result.Message.Contains("already exists"))
                {
                    return Conflict(new { message = result.Message });
                }
                if (result.Message.StartsWith("Not allowed")) return Forbid();
                return BadRequest(new { message = result.Message });
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpDelete("{id:long}")]
    [RequireMenuPermission("DELETE", "CONTENT")]
    public async Task<IActionResult> Delete(long id, [FromQuery] string? rowVersion)
    {
        try
        {
            var result = await _doctorContentService.DeleteContentAsync(id, GetCallerUserId(), rowVersion);
            if (!result.Success)
            {
                if (result.Message == "Content not found.") return NotFound(new { message = result.Message });
                if (result.Message.Contains("modified by another user")
                    || result.Message.Contains("RowVersion is required")
                    || result.Message.Contains("already exists"))
                {
                    return Conflict(new { message = result.Message });
                }
                if (result.Message.StartsWith("Not allowed")) return Forbid();
                return BadRequest(new { message = result.Message });
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPatch("{id:long}/publish")]
    [RequireMenuPermission("EDIT", "CONTENT")]
    public async Task<IActionResult> Publish(long id, [FromBody] PublishContentVM? request)
    {
        return await ChangeStatus(id, request?.RowVersion, publish: true);
    }

    [HttpPatch("{id:long}/unpublish")]
    [RequireMenuPermission("EDIT", "CONTENT")]
    public async Task<IActionResult> Unpublish(long id, [FromBody] PublishContentVM? request)
    {
        return await ChangeStatus(id, request?.RowVersion, publish: false);
    }

    private async Task<IActionResult> ChangeStatus(long id, string? rowVersion, bool publish)
    {
        try
        {
            var result = publish
                ? await _doctorContentService.PublishContentAsync(id, GetCallerUserId(), rowVersion)
                : await _doctorContentService.UnpublishContentAsync(id, GetCallerUserId(), rowVersion);
            if (!result.Success)
            {
                if (result.Message == "Content not found.") return NotFound(new { message = result.Message });
                if (result.Message.Contains("modified by another user")
                    || result.Message.Contains("RowVersion is required")
                    || result.Message.Contains("already exists"))
                {
                    return Conflict(new { message = result.Message });
                }
                if (result.Message.StartsWith("Not allowed")) return Forbid();
                return BadRequest(new { message = result.Message });
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("{id:long}/files")]
    [RequireMenuPermission("ADD", "CONTENT")]
    [RequestSizeLimit(262_144_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> UploadFile(long id, IFormFile? file, [FromForm] bool isPrimary = false)
    {
        if (file == null) return BadRequest(new { message = "File is required." });
        try
        {
            var result = await _doctorContentService.AddFileAsync(id, file, GetCallerUserId(), isPrimary);
            if (!result.Success)
            {
                if (result.Message == "Content not found.") return NotFound(new { message = result.Message });
                if (result.Message.StartsWith("Not allowed")) return Forbid();
                return BadRequest(new { message = result.Message });
            }
            return StatusCode(StatusCodes.Status201Created, new
            {
                fileId = result.File?.FileId,
                result.Message
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpDelete("{id:long}/files/{fileId:long}")]
    [RequireMenuPermission("DELETE", "CONTENT")]
    public async Task<IActionResult> DeleteFile(long id, long fileId)
    {
        try
        {
            var result = await _doctorContentService.DeleteFileAsync(id, fileId, GetCallerUserId());
            if (!result.Success)
            {
                if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)) return NotFound(new { message = result.Message });
                if (result.Message.StartsWith("Not allowed")) return Forbid();
                return BadRequest(new { message = result.Message });
            }
            return Ok(new { message = result.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("{id:long}/files/{fileId:long}")]
    [AllowAnonymous]
    public async Task<IActionResult> DownloadFile(long id, long fileId)
    {
        try
        {
            var callerId = GetOptionalCallerUserId();
            var isManager = callerId.HasValue && await _doctorContentService.IsContentManagerAsync(id, callerId.Value);
            var allowManagerAccess = !isManager || await _menuAuthorizationService.HasMenuPermissionAsync(callerId!.Value, "CONTENT", "VIEW");
            var (file, physicalPath) = await _doctorContentService.GetAccessibleFileAsync(id, fileId, callerId, allowManagerAccess);
            if (file == null) return NotFound(new { message = "File not found." });
            if (physicalPath == null) return NotFound(new { message = "File not found on server." });

            var mime = DoctorContentService.AllowedMimeByExtension.TryGetValue(file.FileExtension ?? string.Empty, out var mimes)
                ? mimes[0]
                : "application/octet-stream";
            Response.Headers["Cache-Control"] = "private, no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            var stream = new FileStream(physicalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var inline = mime.StartsWith("image/") || mime.StartsWith("video/") || mime.StartsWith("audio/") || mime == "application/pdf";
            if (inline)
            {
                return new FileStreamResult(stream, mime) { EnableRangeProcessing = true };
            }
            return File(stream, mime, file.OriginalFileName);
        }
        catch (ContentAuthenticationRequiredException) { return Challenge(); }
    }
}
