namespace MediConnect.API.Models.Authentication;

public class LoginHistory
{
    public long LoginHistoryId { get; set; }

    public int? UserId { get; set; }

    public string? UserName { get; set; }

    public DateTime LoginAt { get; set; }

    public DateTime? LogoutAt { get; set; }

    public string? IpAddress { get; set; }

    public string? UserAgent { get; set; }

    public bool IsSuccessful { get; set; }

    public string? FailureReason { get; set; }
}