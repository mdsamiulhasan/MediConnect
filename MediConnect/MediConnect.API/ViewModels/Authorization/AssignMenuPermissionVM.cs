using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class AssignMenuPermissionVM
{
    [Range(1, int.MaxValue, ErrorMessage = "Menu id must be a positive integer.")]
    public int? MenuId { get; set; }

    public bool CanView { get; set; } = true;

    public bool CanAdd { get; set; }

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public bool CanExport { get; set; }
}
