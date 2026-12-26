namespace MediConnect.API.ViewModels.Authorization;

public class RoleVM
{
    public int RoleId { get; set; }

    public string RoleName { get; set; } = string.Empty;

    public string NormalizedRoleName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsSystemRole { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }
}