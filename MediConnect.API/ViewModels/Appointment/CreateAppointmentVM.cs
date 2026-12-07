using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Appointment;

public class CreateAppointmentVM
{
    [Required]
    public int DoctorId { get; set; }

    [Required]
    public int ChamberId { get; set; }

    [Required]
    public DateTime AppointmentDate { get; set; }

    [Required]
    public TimeSpan AppointmentTime { get; set; }

    [StringLength(1500)]
    public string? ProblemDescription { get; set; }
}
