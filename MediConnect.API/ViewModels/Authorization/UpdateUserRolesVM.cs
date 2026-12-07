using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class UpdateUserRolesVM
{
    [Required]
    public List<int> RoleIds { get; set; } = new();
}