namespace MediConnect.API.ViewModels.Authorization;

public class MenuPermissionSummaryVM
{
    public int MenuId { get; set; }

    public string MenuCode { get; set; } = string.Empty;

    public bool CanView { get; set; }

    public bool CanAdd { get; set; }

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public bool CanExport { get; set; }
}