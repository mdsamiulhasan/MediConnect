namespace MediConnect.API.Models.Authentication;

public class PasswordResetOptions
{
    public int OtpExpiryMinutes { get; set; } = 5;

    public int ResetAuthorizationExpiryMinutes { get; set; } = 10;

    public int MaxOtpAttempts { get; set; } = 5;

    public int RequestCooldownSeconds { get; set; } = 60;

    public int MaxRequestsPerEmailPerHour { get; set; } = 5;
}
