using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models.Role;

public class RoleEditVM
{
    public int? RoleId { get; set; }

    [Required]
    [StringLength(200)]
    public string RoleName { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}
