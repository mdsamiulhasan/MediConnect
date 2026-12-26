using MediConnect.UI.Models.User;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class UsersController : Controller
{
    private readonly UserApiClient _users;
    private readonly UserSessionService _session;
    public UsersController(UserApiClient users, UserSessionService session) { _users = users; _session = session; }

    public async Task<IActionResult> Index()
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        var (ok, data, error) = await _users.GetAllAsync(_session.GetAccessToken());
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data ?? new List<UserListVM>());
    }
}
