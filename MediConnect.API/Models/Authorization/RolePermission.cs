namespace MediConnect.API.Models.Authorization;

public class RolePermission
{
    public int RolePermissionId { get; set; }

    public int RoleId { get; set; }

    public int PermissionId { get; set; }

    public bool IsAllowed { get; set; }

    public DateTime GrantedAt { get; set; }

    public int? GrantedBy { get; set; }
}