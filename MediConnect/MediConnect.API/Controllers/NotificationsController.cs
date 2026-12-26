using MediConnect.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using MediConnect.API.Services.Notifications;
namespace MediConnect.API.Controllers;
[ApiController,Route("api/notifications"),Authorize]
public sealed class NotificationsController : ControllerBase
{
    private readonly NotificationRepository _repository;
    private readonly ILogger<NotificationsController> _logger;
    public NotificationsController(NotificationRepository repository,ILogger<NotificationsController> logger){_repository=repository;_logger=logger;}
    private int? CallerId()=>NotificationCallerIdentity.TryGetUserId(User,out var id)?id:null;
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery]int page=1,[FromQuery]int pageSize=20)
    { var id=CallerId(); if(id is null)return Unauthorized(); if(!await _repository.IsActiveUserAsync(id.Value))return Forbid(); if(page<1||pageSize is <1 or >100||page>int.MaxValue/pageSize+1)return BadRequest(); try { var data=await _repository.GetAsync(id.Value,page,pageSize); return Ok(new{items=data.Items,unreadCount=data.Unread,total=data.Total,page,pageSize}); } catch(SqlException ex) when(ex.Number==208){return Unavailable(ex);} }

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var id = CallerId();
        if (id is null) return Unauthorized();
        if (!await _repository.IsActiveUserAsync(id.Value)) return Forbid();
        try
        {
            var unreadCount = await _repository.GetUnreadCountAsync(id.Value);
            return Ok(new { unreadCount });
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            return Unavailable(ex);
        }
    }
    [HttpPatch("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id)
    { var user=CallerId(); if(user is null)return Unauthorized(); if(!await _repository.IsActiveUserAsync(user.Value))return Forbid(); try{return await _repository.MarkReadAsync(id,user.Value)?Ok():NotFound();}catch(SqlException ex)when(ex.Number==208){return Unavailable(ex);} }
    [HttpPatch("read-all")]
    public async Task<IActionResult> MarkAllRead()
    { var user=CallerId(); if(user is null)return Unauthorized(); if(!await _repository.IsActiveUserAsync(user.Value))return Forbid(); try{return Ok(new{updated=await _repository.MarkAllReadAsync(user.Value)});}catch(SqlException ex)when(ex.Number==208){return Unavailable(ex);} }
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    { var user=CallerId(); if(user is null)return Unauthorized(); if(!await _repository.IsActiveUserAsync(user.Value))return Forbid(); try{return await _repository.DeleteAsync(id,user.Value)?NoContent():NotFound();}catch(SqlException ex)when(ex.Number==208){return Unavailable(ex);} }
    private IActionResult Unavailable(SqlException ex)
    { _logger.LogWarning("Notification schema is unavailable (SQL error {SqlErrorNumber}).",ex.Number); return StatusCode(StatusCodes.Status503ServiceUnavailable,new{message="Notifications are not configured."}); }
}
