using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class PermissionStatusVM
{
    [Required]
    public bool IsActive { get; set; }
}