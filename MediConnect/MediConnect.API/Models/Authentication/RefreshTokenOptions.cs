namespace MediConnect.API.Models.Authentication;

public class RefreshTokenOptions
{
    public int ExpirationDays { get; set; } = 7;
}