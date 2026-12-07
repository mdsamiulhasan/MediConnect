using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Patient;

public class PatientStatusVM
{
    [Required]
    public bool IsActive { get; set; }
}
