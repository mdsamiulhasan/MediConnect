using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Doctor;

public class DoctorStatusVM
{
    [Required]
    public bool IsActive { get; set; }
}
