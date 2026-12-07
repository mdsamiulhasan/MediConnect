using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class RoleStatusVM
{
    [Required]
    public bool IsActive { get; set; }
}