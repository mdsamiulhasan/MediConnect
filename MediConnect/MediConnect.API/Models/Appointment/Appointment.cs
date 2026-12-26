namespace MediConnect.API.Models.Appointment;

public class Appointment
{
    public long AppointmentId { get; set; }
    public string AppointmentNo { get; set; } = string.Empty;
    public int DoctorId { get; set; }
    public long PatientId { get; set; }
    public int ChamberId { get; set; }
    public DateTime AppointmentDate { get; set; }
    public TimeSpan AppointmentTime { get; set; }
    public string? ProblemDescription { get; set; }
    public string AppointmentStatus { get; set; } = "Pending";
    public string BookingSource { get; set; } = "Website";
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? CreatedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public int? ModifiedBy { get; set; }

    // Joined display fields
    public string? DoctorName { get; set; }
    public string? PatientName { get; set; }
    public string? PatientPhone { get; set; }
    public string? ChamberName { get; set; }
}
