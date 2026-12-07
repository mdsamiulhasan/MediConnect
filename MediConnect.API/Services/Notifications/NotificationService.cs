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
            await SafeInsertAsync(admin,"UserRegistered","New account registration","A new account was registered.","User",newUserId,NotificationEventKey.For("registration",newUserId,admin)); }
        catch(Exception ex){_logger.LogError("Could not create user-registration notifications for user {UserId} (error type {ErrorType}).",newUserId,ex.GetType().Name);}
    }
    public async Task AppointmentCreatedAsync(long appointmentId,int actorUserId)
    {
        try { var recipients=await _repository.GetAppointmentRecipientsAsync(appointmentId);
            if(recipients.DoctorUserId is int doctor && doctor!=actorUserId)
                await SafeInsertAsync(doctor,"AppointmentBooked","New appointment","A new appointment is awaiting review.","Appointment",appointmentId,NotificationEventKey.For("appointment-created",appointmentId,doctor)); }
        catch(Exception ex){_logger.LogError("Could not notify recipients for appointment {AppointmentId} (error type {ErrorType}).",appointmentId,ex.GetType().Name);}
    }
    public async Task AppointmentStatusChangedAsync(long appointmentId,string status,int actorUserId)
    {
        try { var recipients=await _repository.GetAppointmentRecipientsAsync(appointmentId);
            var targets=new[]{recipients.DoctorUserId,recipients.PatientUserId}.Where(id=>id.HasValue).Select(id=>id!.Value).Distinct().Where(id=>id!=actorUserId);
            foreach(var recipient in targets)
                await SafeInsertAsync(recipient,"AppointmentStatusChanged","Appointment status updated",$"Your appointment status is now {status}.","Appointment",appointmentId,NotificationEventKey.For("appointment-status",appointmentId,recipient,status)); }
        catch(Exception ex){_logger.LogError("Could not notify recipients for appointment status change {AppointmentId} (error type {ErrorType}).",appointmentId,ex.GetType().Name);}
    }
    public async Task ContentPublishedAsync(long contentId)
    {
        try { foreach(var recipient in await _repository.GetSelectedContentRecipientsAsync(contentId))
            await SafeInsertAsync(recipient,"ContentPublished","New content available","Content you can access has been published.","Content",contentId,NotificationEventKey.For("content-published",contentId,recipient)); }
        catch(Exception ex){_logger.LogError("Could not notify selected recipients for content {ContentId} (error type {ErrorType}).",contentId,ex.GetType().Name);}
    }
    public async Task ContentAccessGrantedAsync(long contentId,IEnumerable<int> userIds)
    {
        foreach(var userId in userIds.Distinct())
            await SafeInsertAsync(userId,"ContentAccessGranted","Content access granted","A Doctor shared content with your account.","Content",contentId,NotificationEventKey.For("content-access",contentId,userId));
    }
    public async Task ContentRoleAccessGrantedAsync(long contentId,IEnumerable<int> roleIds)
    {
        try { foreach(var userId in await _repository.GetActiveUsersInRolesAsync(roleIds))
            await SafeInsertAsync(userId,"ContentAccessGranted","Content access granted","A Doctor shared content with one of your active roles.","Content",contentId,NotificationEventKey.For("content-access",contentId,userId)); }
        catch(Exception ex){_logger.LogError("Could not notify active role members for content {ContentId} (error type {ErrorType}).",contentId,ex.GetType().Name);}
    }
    private async Task SafeInsertAsync(int recipient,string type,string title,string message,string entity,long entityId,string key)
    {
        try { await _repository.InsertEventIfAbsentAsync(recipient,type,title,message,entity,entityId,key); }
        catch(SqlException ex) when(ex.Number==208)
        { _logger.LogWarning("Notifications are unavailable because the approved Notifications schema is not installed (SQL error {SqlErrorNumber}).",ex.Number); }
        catch(Exception ex) { _logger.LogError("Notification persistence failed for event key {EventKey} (error type {ErrorType}).",key,ex.GetType().Name); }
    }
}
