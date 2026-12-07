namespace MediConnect.API.ViewModels.Authorization;

public class UserMenuVM
{
    public int MenuId { get; set; }

    public int? ParentMenuId { get; set; }

    public string MenuName { get; set; } = string.Empty;

    public string MenuCode { get; set; } = string.Empty;

    public string? MenuUrl { get; set; }

    public string? Icon { get; set; }

    public int SortOrder { get; set; }

    public bool CanView { get; set; }

    public bool CanAdd { get; set; }

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public bool CanExport { get; set; }

    public List<UserMenuVM> Children { get; set; } = new();
}