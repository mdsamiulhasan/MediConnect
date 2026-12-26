namespace MediConnect.API.ViewModels.Appointment;

public class AppointmentVM
{
    public long AppointmentId { get; set; }
    public string AppointmentNo { get; set; } = string.Empty;
    public int DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public long PatientId { get; set; }
    public string? PatientName { get; set; }
    public string? PatientPhone { get; set; }
    public int ChamberId { get; set; }
    public string? ChamberName { get; set; }
    public DateTime AppointmentDate { get; set; }
    public TimeSpan AppointmentTime { get; set; }
    public string? ProblemDescription { get; set; }
    public string AppointmentStatus { get; set; } = string.Empty;
    public string BookingSource { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}
