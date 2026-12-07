using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models;

public class LoginViewModel
{
    [Required]
    [StringLength(256)]
    [Display(Name = "Username or email")]
    public string UserNameOrEmail { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 6)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}
