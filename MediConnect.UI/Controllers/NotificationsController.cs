using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;
using System.Net;
namespace MediConnect.UI.Controllers;
public sealed class NotificationsController : Controller
{
    private readonly NotificationsApiClient _api; private readonly UserSessionService _session;
    public NotificationsController(NotificationsApiClient api,UserSessionService session){_api=api;_session=session;}
    [HttpGet]
    public async Task<IActionResult> Index(int page=1)
    {
        if(!_session.IsAuthenticated)return RedirectToAction("Login","Account");
        if(page<1||page>int.MaxValue/20+1)return BadRequest();
        var(status,data)=await _api.GetAsync(_session.GetAccessToken(),page);
        if(status==HttpStatusCode.Unauthorized){_session.SignOut();return RedirectToAction("Login","Account");}
        if(data is null){ViewBag.ErrorMessage=status==HttpStatusCode.ServiceUnavailable?"Notifications are not configured yet.":"Unable to load notifications.";return View(new Models.NotificationPageVM{Page=page,PageSize=20});}
        return View(data);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(long id,int page=1)
    { if(!_session.IsAuthenticated)return RedirectToAction("Login","Account"); var status=await _api.MarkReadAsync(_session.GetAccessToken(),id); if(status==HttpStatusCode.Unauthorized){_session.SignOut();return RedirectToAction("Login","Account");} TempData[status==HttpStatusCode.OK?"SuccessMessage":"ErrorMessage"]=status==HttpStatusCode.OK?"Notification marked as read.":"Unable to update notification."; return RedirectToAction(nameof(Index),new{page}); }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(int page=1)
    { if(!_session.IsAuthenticated)return RedirectToAction("Login","Account"); var status=await _api.MarkAllReadAsync(_session.GetAccessToken()); if(status==HttpStatusCode.Unauthorized){_session.SignOut();return RedirectToAction("Login","Account");} TempData[status==HttpStatusCode.OK?"SuccessMessage":"ErrorMessage"]=status==HttpStatusCode.OK?"Unread notifications marked as read.":"Unable to update notifications."; return RedirectToAction(nameof(Index),new{page}); }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id,int page=1)
    { if(!_session.IsAuthenticated)return RedirectToAction("Login","Account"); var status=await _api.DeleteAsync(_session.GetAccessToken(),id); if(status==HttpStatusCode.Unauthorized){_session.SignOut();return RedirectToAction("Login","Account");} TempData[status==HttpStatusCode.NoContent?"SuccessMessage":"ErrorMessage"]=status==HttpStatusCode.NoContent?"Notification deleted.":"Unable to delete notification."; return RedirectToAction(nameof(Index),new{page}); }
}
