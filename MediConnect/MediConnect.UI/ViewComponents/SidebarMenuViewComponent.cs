using MediConnect.UI.Models;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.ViewComponents;

/// <summary>
/// Loads the signed-in user's menu tree from the API on the server. The access
/// token stays in server session state, so no token is ever written to HTML.
/// </summary>
public class SidebarMenuViewComponent : ViewComponent
{
    private readonly MenuApiClient _menuApiClient;
    private readonly UserSessionService _userSession;

    public SidebarMenuViewComponent(
        MenuApiClient menuApiClient,
        UserSessionService userSession)
    {
        _menuApiClient = menuApiClient;
        _userSession = userSession;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var model = new SidebarMenuModel
        {
            CurrentPath = HttpContext.Request.Path.Value ?? "/",
            IsAuthenticated = _userSession.IsAuthenticated
        };

        if (!model.IsAuthenticated)
        {
            return View(model);
        }

        var result = await _menuApiClient.GetMyMenusAsync(
            _userSession.GetAccessToken(),
            HttpContext.RequestAborted);

        if (!result.IsSuccess)
        {
            model.IsForbidden = result.Status == MenuApiStatus.Forbidden;
            model.ErrorMessage = result.ErrorMessage;
            return View(model);
        }

        model.Menus = result.Menus;
        return View(model);
    }
}
