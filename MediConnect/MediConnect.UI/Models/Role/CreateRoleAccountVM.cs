using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models.Role;

public class CreateRoleAccountVM
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    [Required, StringLength(200)] public string FullName { get; set; } = string.Empty;
    [Required, StringLength(100)] public string UserName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = string.Empty;
    [Phone, StringLength(25)] public string? Phone { get; set; }
    [Required, StringLength(100, MinimumLength = 6), DataType(DataType.Password)] public string Password { get; set; } = string.Empty;
    [Required, Compare(nameof(Password)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = string.Empty;
}
