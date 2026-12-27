namespace MediConnect.API.Models.Authentication;

public class EmailSettings
{
    public string SmtpHost { get; set; } = "smtp.gmail.com";

    public int SmtpPort { get; set; } = 587;

    public string SenderName { get; set; } = "MediConnect";

    public string SenderEmail { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string AppPassword { get; set; } = string.Empty;
}
