using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class PermissionVM
{
    public int PermissionId { get; set; }

    [Required]
    [StringLength(120)]
    public string PermissionName { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string PermissionCode { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string ModuleName { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}