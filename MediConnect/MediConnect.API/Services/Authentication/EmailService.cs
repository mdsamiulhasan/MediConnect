using System.Net;
using System.Net.Mail;
using System.Text;
using MediConnect.API.Models.Authentication;

namespace MediConnect.API.Services.Authentication;

public class EmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<EmailService> _logger;

    public EmailService(EmailSettings settings, ILogger<EmailService> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public async Task SendPasswordResetOtpEmailAsync(
        string recipientEmail,
        string recipientName,
        string otpCode,
        int expiryMinutes,
        CancellationToken cancellationToken = default)
    {
        ValidateSettings();

        var displayName = string.IsNullOrWhiteSpace(recipientName) ? "there" : recipientName.Trim();
        var subject = "Your MediConnect password reset code";
        var htmlBody = BuildHtmlEmail(displayName, otpCode, expiryMinutes);
        var plainTextBody = BuildPlainTextEmail(displayName, otpCode, expiryMinutes);

        using var message = new MailMessage
        {
            From = new MailAddress(_settings.SenderEmail.Trim(), _settings.SenderName.Trim()),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            Body = plainTextBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };
        message.To.Add(new MailAddress(recipientEmail.Trim()));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, "text/html"));

        using var smtpClient = new SmtpClient(_settings.SmtpHost.Trim(), _settings.SmtpPort)
        {
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            EnableSsl = true,
            Credentials = new NetworkCredential(_settings.Username.Trim(), _settings.AppPassword),
            Timeout = 20000
        };

        await smtpClient.SendMailAsync(message, cancellationToken);
        _logger.LogInformation("Password reset OTP email accepted by the SMTP server.");
    }

    private void ValidateSettings()
    {
        if (string.IsNullOrWhiteSpace(_settings.SmtpHost)
            || _settings.SmtpPort <= 0
            || _settings.SmtpPort > 65535
            || string.IsNullOrWhiteSpace(_settings.SenderName)
            || string.IsNullOrWhiteSpace(_settings.SenderEmail)
            || string.IsNullOrWhiteSpace(_settings.Username)
            || string.IsNullOrWhiteSpace(_settings.AppPassword))
        {
            throw new InvalidOperationException("EmailSettings are not fully configured.");
        }
    }

    private static string BuildPlainTextEmail(string displayName, string otpCode, int expiryMinutes) =>
        $"""
        Hello {displayName},

        We received a request to reset the password for your MediConnect account.

        Your 6-digit verification code is:

        {otpCode}

        This code expires in {expiryMinutes} minutes and can only be used once.

        If you did not request a password reset, you can safely ignore this email. Your password will remain unchanged.

        Never share this code with anyone. MediConnect staff will never ask you for your verification code.

        MediConnect
        This is an automated message. Please do not reply to this email.
        """;

    private static string BuildHtmlEmail(string displayName, string otpCode, int expiryMinutes)
    {
        var encodedName = WebUtility.HtmlEncode(displayName);
        var encodedOtp = WebUtility.HtmlEncode(otpCode);

        return $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1.0" />
            <title>Your MediConnect password reset code</title>
        </head>
        <body style="margin:0;padding:0;background-color:#f1f5f9;font-family:'Segoe UI',Tahoma,Geneva,Verdana,sans-serif;color:#0f172a;">
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color:#f1f5f9;padding:32px 12px;">
                <tr>
                    <td align="center">
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:600px;background-color:#ffffff;border-radius:14px;overflow:hidden;border:1px solid #e2e8f0;">
                            <tr>
                                <td style="background:linear-gradient(135deg,#0d6efd 0%,#0ea5e9 100%);padding:28px 32px;">
                                    <table role="presentation" cellspacing="0" cellpadding="0">
                                        <tr>
                                            <td style="width:46px;height:46px;border-radius:12px;background-color:rgba(255,255,255,0.2);text-align:center;vertical-align:middle;font-size:22px;font-weight:700;color:#ffffff;">M</td>
                                            <td style="padding-left:14px;color:#ffffff;">
                                                <div style="font-size:22px;font-weight:700;line-height:1.2;">MediConnect</div>
                                                <div style="font-size:13px;opacity:0.9;margin-top:3px;">Secure account recovery</div>
                                            </td>
                                        </tr>
                                    </table>
                                </td>
                            </tr>
                            <tr>
                                <td style="padding:34px 32px 12px 32px;">
                                    <h1 style="margin:0 0 16px 0;font-size:24px;line-height:1.3;color:#0f172a;">Reset your password</h1>
                                    <p style="margin:0 0 14px 0;font-size:15px;line-height:1.65;color:#334155;">Hello {{encodedName}},</p>
                                    <p style="margin:0 0 20px 0;font-size:15px;line-height:1.65;color:#334155;">We received a request to reset the password for your MediConnect account. Enter the code below to verify your email address and continue.</p>
                                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="margin:0 0 22px 0;">
                                        <tr>
                                            <td align="center" style="padding:22px 16px;background-color:#f8fafc;border:1px solid #e2e8f0;border-radius:10px;">
                                                <div style="font-size:12px;font-weight:600;letter-spacing:0.08em;text-transform:uppercase;color:#64748b;margin-bottom:8px;">Your verification code</div>
                                                <div style="font-family:'Consolas','Courier New',monospace;font-size:34px;font-weight:700;letter-spacing:10px;line-height:1.2;color:#0d6efd;">{{encodedOtp}}</div>
                                            </td>
                                        </tr>
                                    </table>
                                    <p style="margin:0 0 20px 0;padding:14px 16px;background-color:#eff6ff;border-left:4px solid #0d6efd;border-radius:6px;font-size:14px;line-height:1.6;color:#1e3a8a;">
                                        <strong>Important:</strong> This code expires in {{expiryMinutes}} minutes and can only be used once.
                                    </p>
                                    <p style="margin:0 0 8px 0;font-size:13px;line-height:1.65;color:#64748b;">
                                        For your security, never share this code with anyone. MediConnect staff will never ask you for your verification code.
                                    </p>
                                </td>
                            </tr>
                            <tr>
                                <td style="padding:0 32px 30px 32px;">
                                    <div style="padding:16px 18px;background-color:#fff7ed;border:1px solid #fed7aa;border-radius:8px;font-size:13px;line-height:1.65;color:#9a3412;">
                                        <strong>Didn't request this?</strong> If you did not request a password reset, you can safely ignore this email. Your password will remain unchanged, and no action is required.
                                    </div>
                                </td>
                            </tr>
                            <tr>
                                <td style="padding:20px 32px;background-color:#f8fafc;border-top:1px solid #e2e8f0;font-size:12px;line-height:1.6;color:#64748b;">
                                    <div style="font-weight:600;color:#475569;margin-bottom:4px;">MediConnect</div>
                                    This is an automated security email. Please do not reply to this message.
                                </td>
                            </tr>
                        </table>
                    </td>
                </tr>
            </table>
        </body>
        </html>
        """;
    }
}
