using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models.Appointment;

public class PublicAppointmentRequestVM
{
    [Display(Name = "Doctor")]
    public int? DoctorId { get; set; }

    [Required, StringLength(150)]
    [Display(Name = "Patient Name")]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(25)]
    [Display(Name = "Phone Number")]
    public string Phone { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Appointment Date")]
    public DateTime AppointmentDate { get; set; } = DateTime.Today.AddDays(1);

    [Required, StringLength(50)]
    [Display(Name = "Preferred Time")]
    public string PreferredTime { get; set; } = string.Empty;

    [StringLength(1500)]
    [Display(Name = "Problem (optional)")]
    public string? Problem { get; set; }
}
