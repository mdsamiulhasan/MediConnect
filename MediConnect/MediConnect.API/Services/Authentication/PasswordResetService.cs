using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediConnect.API.Data;
using MediConnect.API.Models.Authentication;
using MediConnect.API.Repositories.Authentication;
using MediConnect.API.ViewModels.Authentication;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Services.Authentication;

public class PasswordResetService
{
    public const string GenericForgotPasswordMessage =
        "If an account with that email exists, a 6-digit verification code has been sent.";

    public const string InvalidOtpMessage =
        "Invalid or expired verification code. Please try again or request a new code.";

    public const string InvalidResetAuthorizationMessage =
        "This password reset session is invalid or has expired. Please verify a new code.";

    public const string PasswordResetSuccessMessage =
        "Your password has been reset successfully. Please sign in with your new password.";

    private readonly DbConnectionFactory _connectionFactory;
    private readonly PasswordResetRepository _passwordResetRepository;
    private readonly RefreshTokenRepository _refreshTokenRepository;
    private readonly PasswordHashingService _passwordHashingService;
    private readonly EmailService _emailService;
    private readonly PasswordResetOptions _options;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        DbConnectionFactory connectionFactory,
        PasswordResetRepository passwordResetRepository,
        RefreshTokenRepository refreshTokenRepository,
        PasswordHashingService passwordHashingService,
        EmailService emailService,
        PasswordResetOptions options,
        ILogger<PasswordResetService> logger)
    {
        _connectionFactory = connectionFactory;
        _passwordResetRepository = passwordResetRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHashingService = passwordHashingService;
        _emailService = emailService;
        _options = options;
        _logger = logger;
    }

    public int OtpExpirySeconds => _options.OtpExpiryMinutes * 60;

    public int ResendCooldownSeconds => _options.RequestCooldownSeconds;

    public async Task RequestPasswordResetAsync(
        ForgotPasswordRequestVM request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            _logger.LogInformation("Forgot password processing stopped: email input was empty.");
            return;
        }

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await _passwordResetRepository.GetActiveUserByNormalizedEmailAsync(
            normalizedEmail,
            cancellationToken);

        if (user == null)
        {
            _logger.LogInformation("Forgot password active-user lookup completed. Found=false.");
            return;
        }
        _logger.LogInformation("Forgot password active-user lookup completed. Found=true UserId={UserId}.", user.UserId);

        var nowUtc = DateTime.UtcNow;
        var otp = GenerateOtp();
        var otpHash = HashSecret(otp);

        var tokenId = await _passwordResetRepository.TryCreateOtpAsync(
            user.UserId,
            otpHash,
            nowUtc,
            nowUtc.AddMinutes(_options.OtpExpiryMinutes),
            nowUtc.AddSeconds(-_options.RequestCooldownSeconds),
            nowUtc.AddHours(-1),
            _options.MaxRequestsPerEmailPerHour,
            cancellationToken);

        if (!tokenId.HasValue)
        {
            _logger.LogInformation("Forgot password OTP creation returned no token. UserId={UserId} Reason=RateLimitedOrUserLockUnavailable.", user.UserId);
            return;
        }

        try
        {
            await _emailService.SendPasswordResetOtpEmailAsync(
                user.Email,
                user.FullName,
                otp,
                _options.OtpExpiryMinutes,
                cancellationToken);
            _logger.LogInformation("Forgot password OTP SMTP send completed. UserId={UserId} Status=Success.", user.UserId);

            await TryAuditAsync(
                user.UserId,
                "PasswordResetOtpSent",
                "PasswordResetTokens",
                tokenId.Value.ToString(CultureInfo.InvariantCulture),
                new { channel = "email", expiresInMinutes = _options.OtpExpiryMinutes },
                ipAddress,
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError("Forgot password OTP SMTP send failed. UserId={UserId} ErrorType={ErrorType}.", user.UserId, ex.GetType().Name);

            try
            {
                await _passwordResetRepository.MarkTokenUsedAsync(tokenId.Value, DateTime.UtcNow);
            }
            catch (Exception cleanupException)
            {
                _logger.LogError(
                    "Password reset OTP cleanup failed (error type: {ErrorType}).",
                    cleanupException.GetType().Name);
            }

            await TryAuditAsync(
                user.UserId,
                "PasswordResetOtpDeliveryFailed",
                "PasswordResetTokens",
                tokenId.Value.ToString(CultureInfo.InvariantCulture),
                new { channel = "email" },
                ipAddress,
                CancellationToken.None);
        }
    }

    public async Task<(bool Success, string Message, string ResetAuthToken, int ExpiresInSeconds)> VerifyOtpAsync(
        VerifyPasswordResetOtpVM request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var failure = (false, InvalidOtpMessage, string.Empty, 0);

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Otp))
        {
            return failure;
        }

        var otp = request.Otp.Trim();
        if (otp.Length != 6 || !otp.All(c => c >= '0' && c <= '9'))
        {
            return failure;
        }

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var nowUtc = DateTime.UtcNow;

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync(cancellationToken);
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var user = await _passwordResetRepository.GetActiveUserByNormalizedEmailAsync(
                connection,
                transaction,
                normalizedEmail,
                cancellationToken);

            if (user == null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return failure;
            }

            var otpToken = await _passwordResetRepository.GetActiveOtpForUpdateAsync(
                connection,
                transaction,
                user.UserId,
                cancellationToken);

            if (otpToken == null
                || otpToken.ExpiresAt <= nowUtc
                || otpToken.FailedAttempts >= _options.MaxOtpAttempts)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return failure;
            }

            if (!VerifySecret(otp, otpToken.TokenHash))
            {
                var failedAttempts = otpToken.FailedAttempts + 1;
                var invalidateAtUtc = failedAttempts >= _options.MaxOtpAttempts
                    ? (DateTime?)nowUtc
                    : null;

                await _passwordResetRepository.RecordFailedOtpAttemptAsync(
                    connection,
                    transaction,
                    otpToken.PasswordResetTokenId,
                    failedAttempts,
                    invalidateAtUtc,
                    cancellationToken);

                await transaction.CommitAsync(cancellationToken);

                await TryAuditAsync(
                    user.UserId,
                    "PasswordResetOtpVerificationFailed",
                    "PasswordResetTokens",
                    otpToken.PasswordResetTokenId.ToString(CultureInfo.InvariantCulture),
                    new { failedAttempts, invalidated = invalidateAtUtc.HasValue },
                    ipAddress,
                    CancellationToken.None);

                return failure;
            }

            var rawResetAuthToken = GenerateResetAuthorizationToken();
            var resetAuthTokenHash = HashSecret(rawResetAuthToken);
            var resetAuthTokenExpiresAtUtc = nowUtc.AddMinutes(_options.ResetAuthorizationExpiryMinutes);

            var updated = await _passwordResetRepository.MarkOtpVerifiedAsync(
                connection,
                transaction,
                otpToken.PasswordResetTokenId,
                nowUtc,
                resetAuthTokenHash,
                resetAuthTokenExpiresAtUtc,
                _options.MaxOtpAttempts,
                cancellationToken);

            if (!updated)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return failure;
            }

            await _passwordResetRepository.InvalidateOtherActiveTokensAsync(
                connection,
                transaction,
                user.UserId,
                otpToken.PasswordResetTokenId,
                nowUtc,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            await TryAuditAsync(
                user.UserId,
                "PasswordResetOtpVerified",
                "PasswordResetTokens",
                otpToken.PasswordResetTokenId.ToString(CultureInfo.InvariantCulture),
                new { expiresInMinutes = _options.ResetAuthorizationExpiryMinutes },
                ipAddress,
                CancellationToken.None);

            return (
                true,
                "Verification successful.",
                rawResetAuthToken,
                _options.ResetAuthorizationExpiryMinutes * 60);
        }
        catch
        {
            try { await transaction.RollbackAsync(CancellationToken.None); } catch { /* preserve original exception */ }
            throw;
        }
    }

    public async Task<(bool Success, string Message)> ResetPasswordAsync(
        ResetPasswordVM request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email)
            || string.IsNullOrWhiteSpace(request.ResetAuthToken)
            || request.ResetAuthToken.Length > 512
            || string.IsNullOrWhiteSpace(request.NewPassword)
            || request.NewPassword.Length < 6
            || request.NewPassword.Length > 100
            || !string.Equals(request.NewPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
        {
            return (false, "Please provide matching new passwords between 6 and 100 characters.");
        }

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var resetAuthTokenHash = HashSecret(request.ResetAuthToken.Trim());
        var nowUtc = DateTime.UtcNow;

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync(cancellationToken);
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var userId = await _passwordResetRepository.ConsumeResetAuthorizationAsync(
                connection,
                transaction,
                resetAuthTokenHash,
                normalizedEmail,
                nowUtc,
                cancellationToken);

            if (!userId.HasValue)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return (false, InvalidResetAuthorizationMessage);
            }

            var user = await _passwordResetRepository.GetUserByIdForUpdateAsync(
                connection,
                transaction,
                userId.Value,
                cancellationToken);

            if (user == null || !user.IsActive || user.IsDeleted)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return (false, InvalidResetAuthorizationMessage);
            }

            var newPasswordHash = _passwordHashingService.HashPassword(user, request.NewPassword);

            await _passwordResetRepository.UpdatePasswordAsync(
                connection,
                transaction,
                user.UserId,
                newPasswordHash,
                nowUtc,
                cancellationToken);

            await _passwordResetRepository.MarkAllTokensUsedAsync(
                connection,
                transaction,
                user.UserId,
                nowUtc,
                cancellationToken);

            await _refreshTokenRepository.RevokeAllActiveTokensAsync(
                user.UserId,
                ipAddress,
                transaction);

            await transaction.CommitAsync(cancellationToken);

            await TryAuditAsync(
                user.UserId,
                "PasswordResetCompleted",
                "AppUsers",
                user.UserId.ToString(CultureInfo.InvariantCulture),
                new
                {
                    method = "email_otp",
                    refreshTokensRevoked = true,
                    securityStampRotated = true
                },
                ipAddress,
                CancellationToken.None);

            return (true, PasswordResetSuccessMessage);
        }
        catch
        {
            try { await transaction.RollbackAsync(CancellationToken.None); } catch { /* preserve original exception */ }
            throw;
        }
    }

    private async Task TryAuditAsync(
        int? userId,
        string actionType,
        string tableName,
        string? recordId,
        object? detail,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        try
        {
            var newValue = detail == null ? null : JsonSerializer.Serialize(detail);
            await _passwordResetRepository.InsertAuditLogAsync(
                userId,
                tableName,
                recordId,
                actionType,
                newValue,
                ipAddress,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Password reset audit log could not be written (error type: {ErrorType}).",
                ex.GetType().Name);
        }
    }

    private static string GenerateOtp()
    {
        return RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static string GenerateResetAuthorizationToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashSecret(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToBase64String(hash);
    }

    private static bool VerifySecret(string candidate, string storedHash)
    {
        try
        {
            var candidateHash = SHA256.HashData(Encoding.UTF8.GetBytes(candidate));
            var storedHashBytes = Convert.FromBase64String(storedHash);
            return candidateHash.Length == storedHashBytes.Length
                && CryptographicOperations.FixedTimeEquals(candidateHash, storedHashBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
