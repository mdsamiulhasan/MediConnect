using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authentication;

public class ChangePasswordVM
{
    [Required]
    [StringLength(100, MinimumLength = 6)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 6)]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [Compare("NewPassword", ErrorMessage = "ConfirmNewPassword must match NewPassword.")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}