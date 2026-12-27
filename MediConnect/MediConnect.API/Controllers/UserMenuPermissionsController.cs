using MediConnect.API.Filters;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Controllers;

[ApiController, Route("api/users/{userId:int}/menu-permissions"), Authorize]
public class UserMenuPermissionsController : ControllerBase
{
    private readonly UserMenuPermissionRepository _repository;
    public UserMenuPermissionsController(UserMenuPermissionRepository repository) => _repository = repository;

    [HttpGet, RequirePermission("USERS.VIEW")]
    public async Task<IActionResult> Get(int userId) => Ok(await _repository.GetAsync(userId));

    [HttpPut, RequirePermission("USERS.MANAGE")]
    public async Task<IActionResult> Replace(int userId, [FromBody] SaveUserMenuPermissionsVM request)
    {
        if (userId <= 0 || request.Permissions.Any(p => p.MenuId <= 0 || !p.CanView && (p.CanAdd || p.CanEdit || p.CanDelete || p.CanExport)) || request.Permissions.Select(p => p.MenuId).Distinct().Count() != request.Permissions.Count)
            return BadRequest(new { message = "Menu permission selection is invalid." });
        try { await _repository.ReplaceAsync(userId, request.Permissions); return Ok(new { message = "User menu permissions saved." }); }
        catch (SqlException ex) when (ex.Number == 547) { return BadRequest(new { message = "User or menu was not found." }); }
    }
}
