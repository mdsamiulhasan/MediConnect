namespace MediConnect.API.ViewModels.Authorization;

public class RolePermissionDetailVM
{
    public int RolePermissionId { get; set; }

    public int RoleId { get; set; }

    public int PermissionId { get; set; }

    public string PermissionName { get; set; } = string.Empty;

    public string PermissionCode { get; set; } = string.Empty;

    public string ModuleName { get; set; } = string.Empty;

    public bool IsAllowed { get; set; }

    public DateTime GrantedAt { get; set; }

    public int? GrantedBy { get; set; }
}