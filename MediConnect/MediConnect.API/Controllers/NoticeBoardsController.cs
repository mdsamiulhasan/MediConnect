using System.Security.Claims;
using MediConnect.API.Filters;
using MediConnect.API.Models.NoticeBoard;
using MediConnect.API.Repositories.NoticeBoard;
using MediConnect.API.ViewModels.NoticeBoard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/notice-boards")]
[Authorize]
public class NoticeBoardsController : ControllerBase
{
    private const string MenuCode = "NOTICE_BOARD";

    private readonly NoticeBoardRepository _repository;
    private readonly ILogger<NoticeBoardsController> _logger;

    public NoticeBoardsController(NoticeBoardRepository repository, ILogger<NoticeBoardsController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    [HttpGet("/api/public/notice-boards")]
    [AllowAnonymous]
    public async Task<IActionResult> GetActivePublic()
    {
        try
        {
            var items = await _repository.GetAllAsync(status: "active");
            return Ok(items.Select(item => new
            {
                noticeBoardId = item.NoticeBoardId,
                title = item.Title,
                content = item.Content,
                category = item.Category,
                priority = item.Priority,
                isPinned = item.IsPinned,
                isPublished = item.IsPublished,
                publishFromUtc = item.PublishFromUtc,
                publishToUtc = item.PublishToUtc,
                createdAtUtc = item.CreatedAtUtc
            }).ToList());
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return SchemaUnavailable(ex);
        }
    }

    [HttpGet]
    [RequireMenuPermission("VIEW", MenuCode)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] byte? priority,
        [FromQuery] string? status)
    {
        try
        {
            var items = await _repository.GetAllAsync(search, category, priority, status);
            return Ok(items.Select(Map).ToList());
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return SchemaUnavailable(ex);
        }
    }

    [HttpGet("{id:int}")]
    [RequireMenuPermission("VIEW", MenuCode)]
    public async Task<IActionResult> GetById(int id)
    {
        try
        {
            var item = await _repository.GetByIdAsync(id);
            return item == null ? NotFound(new { message = "Notice Board item not found." }) : Ok(Map(item));
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return SchemaUnavailable(ex);
        }
    }

    [HttpPost]
    [RequireMenuPermission("ADD", MenuCode)]
    public async Task<IActionResult> Create([FromBody] SaveNoticeBoardVM vm)
    {
        try
        {
            var model = ToModel(vm);
            model.CreatedBy = GetActor();
            var id = await _repository.CreateAsync(model);
            return CreatedAtAction(nameof(GetById), new { id }, new { noticeBoardId = id, message = "Notice Board item created." });
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return SchemaUnavailable(ex);
        }
    }

    [HttpPut("{id:int}")]
    [RequireMenuPermission("EDIT", MenuCode)]
    public async Task<IActionResult> Update(int id, [FromBody] SaveNoticeBoardVM vm)
    {
        try
        {
            var model = ToModel(vm);
            model.NoticeBoardId = id;
            model.UpdatedBy = GetActor();
            var updated = await _repository.UpdateAsync(model);
            return updated
                ? Ok(new { message = "Notice Board item updated." })
                : NotFound(new { message = "Notice Board item not found." });
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return SchemaUnavailable(ex);
        }
    }

    [HttpPatch("{id:int}/publish")]
    [RequireMenuPermission("EDIT", MenuCode)]
    public async Task<IActionResult> SetPublished(int id, [FromBody] ToggleNoticeFlagVM vm)
    {
        try
        {
            var updated = await _repository.SetPublishedAsync(id, vm.Value, GetActor());
            return updated
                ? Ok(new { message = vm.Value ? "Notice published." : "Notice unpublished." })
                : NotFound(new { message = "Notice Board item not found." });
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return SchemaUnavailable(ex);
        }
    }

    [HttpPatch("{id:int}/pin")]
    [RequireMenuPermission("EDIT", MenuCode)]
    public async Task<IActionResult> SetPinned(int id, [FromBody] ToggleNoticeFlagVM vm)
    {
        try
        {
            var updated = await _repository.SetPinnedAsync(id, vm.Value, GetActor());
            return updated
                ? Ok(new { message = vm.Value ? "Notice pinned." : "Notice unpinned." })
                : NotFound(new { message = "Notice Board item not found." });
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return SchemaUnavailable(ex);
        }
    }

    [HttpDelete("{id:int}")]
    [RequireMenuPermission("DELETE", MenuCode)]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var deleted = await _repository.DeleteAsync(id, GetActor());
            return deleted
                ? Ok(new { message = "Notice Board item deleted." })
                : NotFound(new { message = "Notice Board item not found." });
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return SchemaUnavailable(ex);
        }
    }

    private string GetActor()
    {
        var actor = User.Identity?.Name
            ?? User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? "system";
        return actor.Length > 100 ? actor[..100] : actor;
    }

    private IActionResult SchemaUnavailable(SqlException ex)
    {
        _logger.LogWarning("Notice Board schema is unavailable (SQL error {SqlErrorNumber}).", ex.Number);
        return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Notice Board is not configured." });
    }

    private static DateTime? NormalizeUtc(DateTime? value)
    {
        if (!value.HasValue) return null;
        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private static NoticeBoardItem ToModel(SaveNoticeBoardVM vm) => new()
    {
        Title = vm.Title,
        Content = vm.Content,
        Category = string.IsNullOrWhiteSpace(vm.Category) ? null : vm.Category.Trim(),
        Priority = vm.Priority,
        IsPinned = vm.IsPinned,
        IsPublished = vm.IsPublished,
        PublishFromUtc = NormalizeUtc(vm.PublishFromUtc),
        PublishToUtc = NormalizeUtc(vm.PublishToUtc)
    };

    private static NoticeBoardVM Map(NoticeBoardItem item) => new()
    {
        NoticeBoardId = item.NoticeBoardId,
        Title = item.Title,
        Content = item.Content,
        Category = item.Category,
        Priority = item.Priority,
        IsPinned = item.IsPinned,
        IsPublished = item.IsPublished,
        PublishFromUtc = item.PublishFromUtc,
        PublishToUtc = item.PublishToUtc,
        CreatedBy = item.CreatedBy,
        CreatedAtUtc = item.CreatedAtUtc,
        UpdatedBy = item.UpdatedBy,
        UpdatedAtUtc = item.UpdatedAtUtc
    };
}
