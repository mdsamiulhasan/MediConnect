namespace MediConnect.API.ViewModels.Authorization;

public class UserMenuPermissionVM
{
    public int UserId { get; set; }
    public int MenuId { get; set; }
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExport { get; set; }
}

public class SaveUserMenuPermissionsVM
{
    public List<UserMenuPermissionVM> Permissions { get; set; } = new();
}
