namespace MediConnect.API.ViewModels.Appointment;

public class AppointmentRequestVM
{
    public long AppointmentRequestId { get; set; }
    public int? DoctorId { get; set; }
    public int? ChamberId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? EmailAddress { get; set; }
    public DateTime? AppointmentDate { get; set; }
    public string? PreferredTime { get; set; }
    public string? Problem { get; set; }
    public string Status { get; set; } = "Pending";
    public string? AdminNotes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? DoctorName { get; set; }
    public string? ChamberName { get; set; }
}

public class UpdateAppointmentRequestStatusVM
{
    public string Status { get; set; } = string.Empty;
    public string? AdminNotes { get; set; }
}
