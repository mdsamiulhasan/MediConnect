using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MediConnect.UI.Models;

public class VerifyOtpViewModel
{
    [Required(ErrorMessage = "Please enter the 6-digit verification code.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "Enter the 6-digit numeric code.")]
    [StringLength(6, MinimumLength = 6, ErrorMessage = "Verification code must be 6 digits.")]
    [Display(Name = "Verification code")]
    public string Otp { get; set; } = string.Empty;

    [BindNever]
    public string MaskedEmail { get; set; } = string.Empty;

    [BindNever]
    public long ExpiresAtUnixMs { get; set; }

    [BindNever]
    public long ResendAvailableAtUnixMs { get; set; }

    [BindNever]
    public bool IsExpired { get; set; }
}
