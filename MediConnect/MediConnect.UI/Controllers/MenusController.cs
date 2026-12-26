using MediConnect.UI.Models.Menu;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class MenusController : Controller
{
    private readonly MenuAdminApiClient _menuApi;
    private readonly UserSessionService _session;
    public MenusController(MenuAdminApiClient menuApi, UserSessionService session) { _menuApi = menuApi; _session = session; }

    public async Task<IActionResult> Index()
    {
        if (!_session.IsAuthenticated) return RedirectToAction("Login", "Account");
        var (ok, data, error) = await _menuApi.GetAllAsync(_session.GetAccessToken());
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data ?? new List<MenuVM>());
    }
}
