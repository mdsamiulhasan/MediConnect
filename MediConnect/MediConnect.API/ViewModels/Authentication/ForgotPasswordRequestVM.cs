using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authentication;

public class ForgotPasswordRequestVM
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;
}