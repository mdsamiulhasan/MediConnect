using MediConnect.API.Models.Authentication;
using MediConnect.API.Repositories.Authentication;
using MediConnect.API.ViewModels.Authentication;
using Microsoft.AspNetCore.Identity;

namespace MediConnect.API.Services.Authentication;

public class LoginService
{
    private readonly LoginRepository _loginRepository;
    private readonly PasswordHashingService _passwordHashingService;
    private readonly JwtTokenService _jwtTokenService;
    private readonly RefreshTokenService _refreshTokenService;
    private readonly LoginLockoutOptions _lockoutOptions;

    public LoginService(
        LoginRepository loginRepository,
        PasswordHashingService passwordHashingService,
        JwtTokenService jwtTokenService,
        RefreshTokenService refreshTokenService,
        LoginLockoutOptions lockoutOptions)
    {
        _loginRepository = loginRepository;
        _passwordHashingService = passwordHashingService;
        _jwtTokenService = jwtTokenService;
        _refreshTokenService = refreshTokenService;
        _lockoutOptions = lockoutOptions;
    }

    public async Task<(bool Success, int StatusCode, string Message, LoginResponseVM? Response)> LoginAsync(
        LoginRequestVM request,
        string? ipAddress,
        string? userAgent)
    {
        var normalizedIdentifier = request.UserNameOrEmail.Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;

        var user = await _loginRepository.GetUserByUserNameOrEmailAsync(normalizedIdentifier);

        if (user == null)
        {
            await _loginRepository.InsertLoginHistoryAsync(new LoginHistory
            {
                UserId = null,
                UserName = request.UserNameOrEmail.Trim(),
                LoginAt = now,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                IsSuccessful = false,
                FailureReason = "Invalid credentials."
            });

            return (false, 401, "Invalid username or password.", null);
        }

        if (!user.IsActive || user.IsDeleted)
        {
            await _loginRepository.InsertLoginHistoryAsync(new LoginHistory
            {
                UserId = user.UserId,
                UserName = user.UserName,
                LoginAt = now,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                IsSuccessful = false,
                FailureReason = "Account is inactive or deleted."
            });

            return (false, 403, "Account is inactive or deleted.", null);
        }

        if (user.LockoutEnabled
            && user.LockoutEnd.HasValue
            && user.LockoutEnd.Value > now)
        {
            await _loginRepository.InsertLoginHistoryAsync(new LoginHistory
            {
                UserId = user.UserId,
                UserName = user.UserName,
                LoginAt = now,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                IsSuccessful = false,
                FailureReason = "Account is locked."
            });

            return (false, 423, "Account is locked. Please try again later.", null);
        }

        var verificationResult = _passwordHashingService.VerifyPassword(
            user,
            user.PasswordHash,
            request.Password);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            var (failedCount, lockoutEnd) = await _loginRepository.RecordFailedLoginAsync(
                user.UserId,
                _lockoutOptions.MaxFailedAttempts,
                _lockoutOptions.LockoutMinutes);

            await _loginRepository.InsertLoginHistoryAsync(new LoginHistory
            {
                UserId = user.UserId,
                UserName = user.UserName,
                LoginAt = now,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                IsSuccessful = false,
                FailureReason = "Invalid password."
            });

            if (lockoutEnd.HasValue && lockoutEnd.Value > now)
            {
                return (false, 423, "Account is locked. Please try again later.", null);
            }

            return (false, 401, "Invalid username or password.", null);
        }

        if (verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            var newHash = _passwordHashingService.HashPassword(user, request.Password);
            await _loginRepository.UpdatePasswordHashAsync(user.UserId, newHash);
            user.PasswordHash = newHash;
        }

        await _loginRepository.ResetFailedLoginAsync(user.UserId, now);

        var roles = await _loginRepository.GetUserRolesAsync(user.UserId);

        await _loginRepository.InsertLoginHistoryAsync(new LoginHistory
        {
            UserId = user.UserId,
            UserName = user.UserName,
            LoginAt = now,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            IsSuccessful = true,
            FailureReason = null
        });

        var accessToken = _jwtTokenService.GenerateAccessToken(user, roles);
        var refreshToken = await _refreshTokenService.IssueRefreshTokenAsync(user.UserId, ipAddress);

        var response = new LoginResponseVM
        {
            UserId = user.UserId,
            FullName = user.FullName,
            UserName = user.UserName,
            Email = user.Email,
            Roles = roles,
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            TokenType = "Bearer",
            ExpiresIn = _jwtTokenService.AccessTokenExpirationMinutes * 60
        };

        return (true, 200, "Login successful.", response);
    }
}