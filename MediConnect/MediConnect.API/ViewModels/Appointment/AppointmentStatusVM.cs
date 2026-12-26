using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Appointment;

public class AppointmentStatusVM
{
    [Required]
    [StringLength(30)]
    public string Status { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Notes { get; set; }
}
