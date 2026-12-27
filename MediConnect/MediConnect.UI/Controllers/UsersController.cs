using MediConnect.UI.Models.User;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class UsersController : Controller
{
    private readonly UserApiClient _users;
    private readonly UserSessionService _session;
    private readonly MenuAdminApiClient _menus;
    public UsersController(UserApiClient users, UserSessionService session, MenuAdminApiClient menus) { _users = users; _session = session; _menus = menus; }

    public async Task<IActionResult> Index()
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        if (!_session.IsSuperAdmin) return StatusCode(StatusCodes.Status403Forbidden);
        var (ok, data, error) = await _users.GetAllAsync(_session.GetAccessToken());
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data ?? new List<UserListVM>());
    }

    [HttpGet]
    public async Task<IActionResult> MenuPermissions(int id)
    {
        if (!_session.IsAuthenticated) return Unauthorized(); if (!_session.IsSuperAdmin) return StatusCode(StatusCodes.Status403Forbidden);
        var token = _session.GetAccessToken();
        var (menusOk, menus, _) = await _menus.GetAllAsync(token, false);
        var (grantsOk, grants) = await _menus.GetUserPermissionsAsync(id, token);
        if (!menusOk || !grantsOk) return StatusCode(502);
        return Json(new { menus, grants });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMenuPermissions(int id, [FromBody] List<UserMenuGrantVM> grants)
    {
        if (!_session.IsAuthenticated) return Unauthorized(); if (!_session.IsSuperAdmin) return StatusCode(StatusCodes.Status403Forbidden);
        return await _menus.SaveUserPermissionsAsync(id, grants ?? new(), _session.GetAccessToken()) ? Ok() : StatusCode(502);
    }
}
