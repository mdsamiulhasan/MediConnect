namespace MediConnect.API.ViewModels.Authorization;

public class RoleMenuPermissionVM
{
    public int RoleMenuPermissionId { get; set; }

    public int RoleId { get; set; }

    public int MenuId { get; set; }

    public bool CanView { get; set; }

    public bool CanAdd { get; set; }

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public bool CanExport { get; set; }
}