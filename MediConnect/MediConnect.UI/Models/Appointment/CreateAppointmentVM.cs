using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models.Appointment;

public class CreateAppointmentVM
{
    [Required]
    [Display(Name = "Doctor")]
    public int DoctorId { get; set; }

    [Required]
    [Display(Name = "Chamber")]
    public int ChamberId { get; set; }

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Appointment Date")]
    public DateTime AppointmentDate { get; set; } = DateTime.Today;

    [Required]
    [Display(Name = "Appointment Time")]
    public TimeSpan AppointmentTime { get; set; }

    [StringLength(1500)]
    [Display(Name = "Problem Description")]
    public string? ProblemDescription { get; set; }
}
