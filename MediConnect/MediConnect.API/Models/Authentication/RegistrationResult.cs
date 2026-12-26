namespace MediConnect.API.Models.Authentication;

public class RegistrationResult
{
    public bool Success { get; set; }

    public int UserId { get; set; }

    public bool IsDuplicate { get; set; }

    public string Message { get; set; } = string.Empty;
}