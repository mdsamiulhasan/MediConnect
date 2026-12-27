using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authentication;

public class ResetPasswordVM
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(512)]
    public string ResetAuthToken { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 6)]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [Compare("NewPassword", ErrorMessage = "ConfirmNewPassword must match NewPassword.")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
