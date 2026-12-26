using MediConnect.API.Repositories.Public;
using MediConnect.API.Repositories.Appointment;
using MediConnect.API.Repositories;
using MediConnect.API.ViewModels.Public;
using AppointmentRequestModel = MediConnect.API.Models.Appointment.AppointmentRequest;

namespace MediConnect.API.Services.Public;

public class PublicInquiryService
{
    private readonly PublicInquiryRepository _repo;
    private readonly AppointmentRequestRepository _appointmentRequestRepository;
    private readonly NotificationRepository _notificationRepository;
    private readonly ILogger<PublicInquiryService> _logger;
    public PublicInquiryService(PublicInquiryRepository repo, AppointmentRequestRepository appointmentRequestRepository, NotificationRepository notificationRepository, ILogger<PublicInquiryService> logger)
    {
        _repo = repo;
        _appointmentRequestRepository = appointmentRequestRepository;
        _notificationRepository = notificationRepository;
        _logger = logger;
    }

    public async Task<(bool Ok, string Message)> SubmitContactAsync(PublicContactRequest req)
    {
        var name = req.Name.Trim();
        var email = req.Email.Trim();
        var subject = string.IsNullOrWhiteSpace(req.Subject) ? "Website Contact" : req.Subject.Trim();
        var message = req.Message.Trim();
        if (name.Length == 0 || email.Length == 0 || message.Length == 0)
            return (false, "Name, email, and message are required.");

        var messageId = await _repo.CreateContactMessageAsync(name, email, null, subject, message);

        try
        {
            var admins = await _notificationRepository.GetSuperAdminRecipientsAsync();
            foreach (var adminUserId in admins)
            {
                await _notificationRepository.InsertEventIfAbsentAsync(
                    adminUserId,
                    "ContactMessage",
                    "New contact message",
                    $"{name} sent a message: {subject}",
                    "ContactMessage",
                    messageId,
                    $"contact-message:{messageId}:user:{adminUserId}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Contact message saved but notification could not be created. ContactMessageId={ContactMessageId}", messageId);
        }

        return (true, "Your message has been received. We will get back to you by email soon.");
    }

    public async Task<(bool Ok, string Message)> SubmitAppointmentRequestAsync(PublicAppointmentRequest req)
    {
        var name = req.Name.Trim();
        var phone = req.Phone.Trim();
        var time = req.PreferredTime.Trim();
        if (name.Length == 0 || phone.Length == 0 || time.Length == 0)
            return (false, "Name, phone, date, and preferred time are required.");

        var date = req.AppointmentDate.Date;
        if (date < DateTime.UtcNow.Date)
            return (false, "Appointment date cannot be in the past.");

        await _appointmentRequestRepository.CreateAsync(new AppointmentRequestModel
        {
            DoctorId = req.DoctorId > 0 ? req.DoctorId : null,
            PatientName = name,
            PhoneNumber = phone,
            AppointmentDate = date,
            PreferredTime = time,
            Problem = string.IsNullOrWhiteSpace(req.Problem) ? null : req.Problem.Trim(),
            Status = "Pending"
        });

        return (true, "Appointment request submitted successfully. We will contact you to confirm.");
    }
}
