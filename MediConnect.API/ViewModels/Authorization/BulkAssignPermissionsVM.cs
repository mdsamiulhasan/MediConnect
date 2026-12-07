using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class BulkAssignPermissionsVM
{
    [Required]
    public List<int> PermissionIds { get; set; } = new();

    public bool IsAllowed { get; set; } = true;
}