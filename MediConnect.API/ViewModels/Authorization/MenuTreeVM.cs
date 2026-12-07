namespace MediConnect.API.ViewModels.Authorization;

public class MenuTreeVM
{
    public int MenuId { get; set; }

    public int? ParentMenuId { get; set; }

    public string MenuName { get; set; } = string.Empty;

    public string MenuCode { get; set; } = string.Empty;

    public string? MenuUrl { get; set; }

    public string? Icon { get; set; }

    public int SortOrder { get; set; }

    public bool IsVisible { get; set; }

    public bool IsActive { get; set; }

    public List<MenuTreeVM> Children { get; set; } = new();
}