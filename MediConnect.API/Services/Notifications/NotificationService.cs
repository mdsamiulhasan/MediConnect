using MediConnect.API.Repositories;
using Microsoft.Data.SqlClient;
namespace MediConnect.API.Services.Notifications;

public sealed class NotificationService
{
    private readonly NotificationRepository _repository;
    private readonly ILogger<NotificationService> _logger;
    public NotificationService(NotificationRepository repository,ILogger<NotificationService> logger){_repository=repository;_logger=logger;}

    public async Task UserRegisteredAsync(int newUserId)
    {
        try { foreach(var admin in await _repository.GetSuperAdminRecipientsAsync())
            await SafeInsertAsync(admin,"UserRegistered","New account registration","A new account was registered.","User",newUserId,$"registration:user:{newUserId}:admin:{admin}"); }
        catch(Exception ex){_logger.LogError(ex,"Could not create user-registration notifications for user {UserId}.",newUserId);}
    }
    public async Task AppointmentCreatedAsync(long appointmentId,int actorUserId)
    {
        try { var recipients=await _repository.GetAppointmentRecipientsAsync(appointmentId);
            if(recipients.DoctorUserId is int doctor && doctor!=actorUserId)
                await SafeInsertAsync(doctor,"AppointmentBooked","New appointment","A new appointment is awaiting review.","Appointment",appointmentId,$"appointment:{appointmentId}:created:user:{doctor}"); }
        catch(Exception ex){_logger.LogError(ex,"Could not notify recipients for appointment {AppointmentId}.",appointmentId);}
    }
    public async Task AppointmentStatusChangedAsync(long appointmentId,string status,int actorUserId)
    {
        try { var recipients=await _repository.GetAppointmentRecipientsAsync(appointmentId);
            var targets=new[]{recipients.DoctorUserId,recipients.PatientUserId}.Where(id=>id.HasValue).Select(id=>id!.Value).Distinct().Where(id=>id!=actorUserId);
            foreach(var recipient in targets)
                await SafeInsertAsync(recipient,"AppointmentStatusChanged","Appointment status updated",$"Your appointment status is now {status}.","Appointment",appointmentId,$"appointment:{appointmentId}:status:{status}:user:{recipient}"); }
        catch(Exception ex){_logger.LogError(ex,"Could not notify recipients for appointment status change {AppointmentId}.",appointmentId);}
    }
    public async Task ContentPublishedAsync(long contentId)
    {
        try { foreach(var recipient in await _repository.GetSelectedContentRecipientsAsync(contentId))
            await SafeInsertAsync(recipient,"ContentPublished","New content available","Content you can access has been published.","Content",contentId,$"content:{contentId}:published:user:{recipient}"); }
        catch(Exception ex){_logger.LogError(ex,"Could not notify selected recipients for content {ContentId}.",contentId);}
    }
    public async Task ContentAccessGrantedAsync(long contentId,IEnumerable<int> userIds)
    {
        foreach(var userId in userIds.Distinct())
            await SafeInsertAsync(userId,"ContentAccessGranted","Content access granted","A Doctor shared content with your account.","Content",contentId,$"content:{contentId}:access:user:{userId}");
    }
    private async Task SafeInsertAsync(int recipient,string type,string title,string message,string entity,long entityId,string key)
    {
        try { await _repository.InsertEventIfAbsentAsync(recipient,type,title,message,entity,entityId,key); }
        catch(SqlException ex) when(ex.Number==208)
        { _logger.LogWarning("Notifications are unavailable because the approved Notifications schema is not installed (SQL error {SqlErrorNumber}).",ex.Number); }
        catch(Exception ex) { _logger.LogError(ex,"Notification persistence failed for event key {EventKey}.",key); }
    }
}
