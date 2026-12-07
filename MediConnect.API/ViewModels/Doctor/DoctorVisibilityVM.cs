using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Doctor;

public sealed class DoctorVisibilityVM
{
    [Required]
    public bool? IsPublic { get; set; }
}
