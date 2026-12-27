namespace MediConnect.API.Models.Authentication;

public class PasswordResetToken
{
    public long PasswordResetTokenId { get; set; }

    public int UserId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    public DateTime? UsedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public int FailedAttempts { get; set; }

    public DateTime? VerifiedAt { get; set; }

    public string? ResetAuthTokenHash { get; set; }

    public DateTime? ResetAuthTokenExpiresAt { get; set; }
}
