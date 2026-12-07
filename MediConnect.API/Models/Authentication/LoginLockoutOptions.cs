namespace MediConnect.API.Models.Authentication;

public class LoginLockoutOptions
{
    public int MaxFailedAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;
}