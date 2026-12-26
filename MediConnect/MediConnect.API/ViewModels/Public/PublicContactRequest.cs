using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Public;

public class PublicContactRequest
{
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Subject { get; set; }

    [Required, StringLength(3000)]
    public string Message { get; set; } = string.Empty;
}
