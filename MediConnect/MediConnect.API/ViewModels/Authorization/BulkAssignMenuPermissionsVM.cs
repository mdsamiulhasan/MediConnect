using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class BulkAssignMenuPermissionsVM
{
    [Required(ErrorMessage = "At least one menu id is required.")]
    [MinLength(1, ErrorMessage = "At least one menu id is required.")]
    public List<int> MenuIds { get; set; } = new();

    public bool CanView { get; set; } = true;

    public bool CanAdd { get; set; }

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public bool CanExport { get; set; }
}
