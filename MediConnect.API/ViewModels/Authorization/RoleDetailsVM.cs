namespace MediConnect.API.ViewModels.Authorization;

public class RoleDetailsVM
{
    public int RoleId { get; set; }

    public string RoleName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsSystemRole { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<PermissionVM> Permissions { get; set; } = new();
}