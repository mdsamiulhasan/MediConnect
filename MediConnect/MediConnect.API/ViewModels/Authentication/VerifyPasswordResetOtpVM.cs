using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authentication;

public class VerifyPasswordResetOtpVM
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be exactly 6 digits.")]
    [StringLength(6, MinimumLength = 6)]
    public string Otp { get; set; } = string.Empty;
}
