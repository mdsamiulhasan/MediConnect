using MediConnect.API.Data;
using MediConnect.API.Models.Authentication;
using MediConnect.API.Repositories.Authentication;
using MediConnect.API.ViewModels.Authentication;
using Microsoft.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;

namespace MediConnect.API.Services.Authentication;

public class RefreshTokenService
{
    private readonly DbConnectionFactory _connectionFactory;
    private readonly RefreshTokenRepository _refreshTokenRepository;
    private readonly LoginRepository _loginRepository;
    private readonly JwtTokenService _jwtTokenService;
    private readonly RefreshTokenOptions _options;

    public RefreshTokenService(
        DbConnectionFactory connectionFactory,
        RefreshTokenRepository refreshTokenRepository,
        LoginRepository loginRepository,
        JwtTokenService jwtTokenService,
        RefreshTokenOptions options)
    {
        _connectionFactory = connectionFactory;
        _refreshTokenRepository = refreshTokenRepository;
        _loginRepository = loginRepository;
        _jwtTokenService = jwtTokenService;
        _options = options;
    }

    public string GenerateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public string HashRefreshToken(string refreshToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
        return Convert.ToBase64String(bytes);
    }

    public async Task<string> IssueRefreshTokenAsync(int userId, string? createdByIp)
    {
        var rawToken = GenerateRefreshToken();
        var tokenHash = HashRefreshToken(rawToken);

        var refreshToken = new RefreshToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(_options.ExpirationDays),
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = createdByIp
        };

        await _refreshTokenRepository.CreateRefreshTokenAsync(refreshToken);

        return rawToken;
    }

    public async Task<(bool Success, int StatusCode, string Message, RefreshTokenResponseVM? Response)> RefreshAsync(
        string refreshToken,
        string? ipAddress)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return (false, 400, "Refresh token is required.", null);
        }

        var tokenHash = HashRefreshToken(refreshToken);

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        try
        {
            var consumedToken = await _refreshTokenRepository.TryConsumeRefreshTokenAsync(
                tokenHash,
                ipAddress,
                transaction);

            if (consumedToken == null)
            {
                await transaction.RollbackAsync();
                return (false, 401, "Invalid or expired refresh token.", null);
            }

            var user = await _loginRepository.GetUserByIdAsync(consumedToken.UserId);
            if (user == null || !user.IsActive || user.IsDeleted)
            {
                await _refreshTokenRepository.RevokeAllActiveTokensAsync(consumedToken.UserId, ipAddress, transaction);
                await transaction.CommitAsync();
                return (false, 401, "Invalid or expired refresh token.", null);
            }

            var roles = await _loginRepository.GetUserRolesAsync(user.UserId);

            var accessToken = _jwtTokenService.GenerateAccessToken(user, roles);
            var newRefreshToken = GenerateRefreshToken();
            var newRefreshTokenHash = HashRefreshToken(newRefreshToken);

            var newToken = new RefreshToken
            {
                UserId = user.UserId,
                TokenHash = newRefreshTokenHash,
                ExpiresAt = DateTime.UtcNow.AddDays(_options.ExpirationDays),
                CreatedAt = DateTime.UtcNow,
                CreatedByIp = ipAddress
            };

            await _refreshTokenRepository.CreateRefreshTokenAsync(newToken, transaction);
            await _refreshTokenRepository.UpdateReplacedByTokenHashAsync(
                consumedToken.RefreshTokenId,
                newRefreshTokenHash,
                transaction);

            await transaction.CommitAsync();

            var response = new RefreshTokenResponseVM
            {
                AccessToken = accessToken,
                RefreshToken = newRefreshToken,
                TokenType = "Bearer",
                ExpiresIn = _jwtTokenService.AccessTokenExpirationMinutes * 60
            };

            return (true, 200, "Token refreshed successfully.", response);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
