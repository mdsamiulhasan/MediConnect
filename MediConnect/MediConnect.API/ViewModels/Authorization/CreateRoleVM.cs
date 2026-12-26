using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class CreateRoleVM
{
    [Required]
    [StringLength(200)]
    public string RoleName { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    public bool IsSystemRole { get; set; }

    public bool IsActive { get; set; } = true;
}