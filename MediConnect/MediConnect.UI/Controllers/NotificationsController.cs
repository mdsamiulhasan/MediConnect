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

    [HttpGet]
    public async Task<IActionResult> UnreadCount()
    {
        if (!_session.IsAuthenticated) return Unauthorized();
        var (status, unreadCount) = await _api.GetUnreadCountAsync(_session.GetAccessToken());
        if (status == HttpStatusCode.Unauthorized) { _session.SignOut(); return Unauthorized(); }
        if (status == HttpStatusCode.ServiceUnavailable) return StatusCode(StatusCodes.Status503ServiceUnavailable, new { unreadCount = 0 });
        if ((int)status >= 400) return StatusCode((int)status, new { unreadCount = 0 });
        return Ok(new { unreadCount });
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(long id,int page=1)
    { if(!_session.IsAuthenticated)return RedirectToAction("Login","Account"); var status=await _api.MarkReadAsync(_session.GetAccessToken(),id); if(status==HttpStatusCode.Unauthorized){_session.SignOut();return RedirectToAction("Login","Account");} TempData[status==HttpStatusCode.OK?"SuccessMessage":"ErrorMessage"]=status==HttpStatusCode.OK?"Notification marked as read.":"Unable to update notification."; return RedirectToAction(nameof(Index),new{page}); }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkReadAjax(long id)
    {
        if (!_session.IsAuthenticated) return Unauthorized();
        var status = await _api.MarkReadAsync(_session.GetAccessToken(), id);
        if (status == HttpStatusCode.Unauthorized) { _session.SignOut(); return Unauthorized(); }
        if (status != HttpStatusCode.OK) return StatusCode((int)status, new { ok = false });
        var (_, unreadCount) = await _api.GetUnreadCountAsync(_session.GetAccessToken());
        return Ok(new { ok = true, unreadCount });
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(int page=1)
    { if(!_session.IsAuthenticated)return RedirectToAction("Login","Account"); var status=await _api.MarkAllReadAsync(_session.GetAccessToken()); if(status==HttpStatusCode.Unauthorized){_session.SignOut();return RedirectToAction("Login","Account");} TempData[status==HttpStatusCode.OK?"SuccessMessage":"ErrorMessage"]=status==HttpStatusCode.OK?"Unread notifications marked as read.":"Unable to update notifications."; return RedirectToAction(nameof(Index),new{page}); }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllReadAjax()
    {
        if (!_session.IsAuthenticated) return Unauthorized();
        var status = await _api.MarkAllReadAsync(_session.GetAccessToken());
        if (status == HttpStatusCode.Unauthorized) { _session.SignOut(); return Unauthorized(); }
        if (status != HttpStatusCode.OK) return StatusCode((int)status, new { ok = false });
        return Ok(new { ok = true, unreadCount = 0 });
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id,int page=1)
    { if(!_session.IsAuthenticated)return RedirectToAction("Login","Account"); var status=await _api.DeleteAsync(_session.GetAccessToken(),id); if(status==HttpStatusCode.Unauthorized){_session.SignOut();return RedirectToAction("Login","Account");} TempData[status==HttpStatusCode.NoContent?"SuccessMessage":"ErrorMessage"]=status==HttpStatusCode.NoContent?"Notification deleted.":"Unable to delete notification."; return RedirectToAction(nameof(Index),new{page}); }
}
