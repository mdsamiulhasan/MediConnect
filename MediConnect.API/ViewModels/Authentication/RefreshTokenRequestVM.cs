using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authentication;

public class RefreshTokenRequestVM
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}