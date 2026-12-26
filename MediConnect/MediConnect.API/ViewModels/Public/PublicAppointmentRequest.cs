using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Public;

public class PublicAppointmentRequest
{
    public int? DoctorId { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(25)]
    public string Phone { get; set; } = string.Empty;

    [Required]
    public DateTime AppointmentDate { get; set; }

    [Required, StringLength(50)]
    public string PreferredTime { get; set; } = string.Empty;

    [StringLength(1500)]
    public string? Problem { get; set; }
}
