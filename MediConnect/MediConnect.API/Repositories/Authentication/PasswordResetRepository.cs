using MediConnect.API.Data;
using MediConnect.API.Models.Authentication;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authentication;

public class PasswordResetRepository
{
    private readonly DbConnectionFactory _connectionFactory;
    private readonly ILogger<PasswordResetRepository> _logger;

    public PasswordResetRepository(DbConnectionFactory connectionFactory, ILogger<PasswordResetRepository> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<AppUser?> GetActiveUserByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync(cancellationToken);
        using (var identityCommand = new SqlCommand("SELECT @@SERVERNAME, DB_NAME()", connection))
        using (var identityReader = await identityCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (await identityReader.ReadAsync(cancellationToken))
                _logger.LogInformation("Password reset SQL connection opened. Server={SqlServer} Database={Database}.", identityReader.GetString(0), identityReader.GetString(1));
        }
        return await GetActiveUserByNormalizedEmailAsync(connection, null, normalizedEmail, cancellationToken);
    }

    public async Task<AppUser?> GetActiveUserByNormalizedEmailAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
SELECT TOP 1
    UserId,
    FullName,
    UserName,
    Email,
    NormalizedEmail,
    IsEmailConfirmed,
    IsActive,
    IsDeleted
FROM dbo.AppUsers
WHERE NormalizedEmail = @NormalizedEmail
  AND IsActive = 1
  AND IsDeleted = 0
ORDER BY UserId", connection, transaction);

        command.Parameters.AddWithValue("@NormalizedEmail", normalizedEmail);

        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            _logger.LogInformation("Password reset active-user lookup returned no eligible user.");
            return null;
        }

        _logger.LogInformation("Password reset active-user lookup returned eligible user. UserId={UserId}.", reader.GetInt32(reader.GetOrdinal("UserId")));

        return new AppUser
        {
            UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
            FullName = reader.GetString(reader.GetOrdinal("FullName")),
            UserName = reader.GetString(reader.GetOrdinal("UserName")),
            Email = reader.GetString(reader.GetOrdinal("Email")),
            NormalizedEmail = reader.GetString(reader.GetOrdinal("NormalizedEmail")),
            IsEmailConfirmed = reader.GetBoolean(reader.GetOrdinal("IsEmailConfirmed")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            IsDeleted = reader.GetBoolean(reader.GetOrdinal("IsDeleted"))
        };
    }

    public async Task<long?> TryCreateOtpAsync(
        int userId,
        string otpHash,
        DateTime nowUtc,
        DateTime expiresAtUtc,
        DateTime cooldownSinceUtc,
        DateTime hourSinceUtc,
        int maxRequestsPerHour,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("OTP creation entered. UserId={UserId}.", userId);
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync(cancellationToken);
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            // Serialize concurrent OTP requests for the same account.
            using (var lockCommand = new SqlCommand(@"
SELECT UserId
FROM dbo.AppUsers WITH (UPDLOCK, HOLDLOCK)
WHERE UserId = @UserId", connection, transaction))
            {
                lockCommand.Parameters.AddWithValue("@UserId", userId);
                var lockedUserId = await lockCommand.ExecuteScalarAsync(cancellationToken);
                if (lockedUserId == null || lockedUserId == DBNull.Value)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    return null;
                }
            }

            using (var checkCommand = new SqlCommand(@"
SELECT CASE WHEN
    EXISTS
    (
        SELECT 1
        FROM dbo.PasswordResetTokens WITH (UPDLOCK, HOLDLOCK)
        WHERE UserId = @UserId
          AND CreatedAt > @CooldownSinceUtc
    )
    OR
    (
        SELECT COUNT(*)
        FROM dbo.PasswordResetTokens
        WHERE UserId = @UserId
          AND CreatedAt > @HourSinceUtc
    ) >= @MaxRequestsPerHour
THEN 1 ELSE 0 END", connection, transaction))
            {
                checkCommand.Parameters.AddWithValue("@UserId", userId);
                checkCommand.Parameters.AddWithValue("@CooldownSinceUtc", cooldownSinceUtc);
                checkCommand.Parameters.AddWithValue("@HourSinceUtc", hourSinceUtc);
                checkCommand.Parameters.AddWithValue("@MaxRequestsPerHour", maxRequestsPerHour);

                var blocked = Convert.ToInt32(await checkCommand.ExecuteScalarAsync(cancellationToken)) == 1;
                _logger.LogInformation("OTP cooldown/hourly limit check completed. UserId={UserId} Limited={Limited}.", userId, blocked);
                if (blocked)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    return null;
                }
            }

            using (var invalidateCommand = new SqlCommand(@"
UPDATE dbo.PasswordResetTokens
SET UsedAt = @NowUtc,
    ResetAuthTokenHash = NULL,
    ResetAuthTokenExpiresAt = NULL
WHERE UserId = @UserId
  AND UsedAt IS NULL", connection, transaction))
            {
                invalidateCommand.Parameters.AddWithValue("@NowUtc", nowUtc);
                invalidateCommand.Parameters.AddWithValue("@UserId", userId);
                await invalidateCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            long tokenId;
            using (var insertCommand = new SqlCommand(@"
INSERT INTO dbo.PasswordResetTokens
(
    UserId,
    TokenHash,
    ExpiresAt,
    UsedAt,
    CreatedAt,
    FailedAttempts,
    VerifiedAt,
    ResetAuthTokenHash,
    ResetAuthTokenExpiresAt
)
OUTPUT INSERTED.PasswordResetTokenId
VALUES
(
    @UserId,
    @TokenHash,
    @ExpiresAt,
    NULL,
    @CreatedAt,
    0,
    NULL,
    NULL,
    NULL
)", connection, transaction))
            {
                insertCommand.Parameters.AddWithValue("@UserId", userId);
                insertCommand.Parameters.AddWithValue("@TokenHash", otpHash);
                insertCommand.Parameters.AddWithValue("@ExpiresAt", expiresAtUtc);
                insertCommand.Parameters.AddWithValue("@CreatedAt", nowUtc);

                var result = await insertCommand.ExecuteScalarAsync(cancellationToken);
                tokenId = Convert.ToInt64(result);
                _logger.LogInformation("OTP insert executed. UserId={UserId} Inserted=true.", userId);
            }

            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("OTP transaction committed. UserId={UserId}.", userId);
            return tokenId;
        }
        catch (Exception ex)
        {
            _logger.LogError("OTP creation database operation failed. UserId={UserId} ErrorType={ErrorType}.", userId, ex.GetType().Name);
            try { await transaction.RollbackAsync(CancellationToken.None); } catch { /* preserve original exception */ }
            throw;
        }
    }

    public async Task MarkTokenUsedAsync(long tokenId, DateTime usedAtUtc)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.PasswordResetTokens
SET UsedAt = @UsedAtUtc,
    ResetAuthTokenHash = NULL,
    ResetAuthTokenExpiresAt = NULL
WHERE PasswordResetTokenId = @PasswordResetTokenId
  AND UsedAt IS NULL", connection);

        command.Parameters.AddWithValue("@UsedAtUtc", usedAtUtc);
        command.Parameters.AddWithValue("@PasswordResetTokenId", tokenId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<PasswordResetToken?> GetActiveOtpForUpdateAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int userId,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
SELECT TOP 1
    PasswordResetTokenId,
    UserId,
    TokenHash,
    ExpiresAt,
    UsedAt,
    CreatedAt,
    FailedAttempts,
    VerifiedAt,
    ResetAuthTokenHash,
    ResetAuthTokenExpiresAt
FROM dbo.PasswordResetTokens WITH (UPDLOCK, HOLDLOCK)
WHERE UserId = @UserId
  AND UsedAt IS NULL
  AND VerifiedAt IS NULL
ORDER BY CreatedAt DESC, PasswordResetTokenId DESC", connection, transaction);

        command.Parameters.AddWithValue("@UserId", userId);

        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new PasswordResetToken
        {
            PasswordResetTokenId = reader.GetInt64(reader.GetOrdinal("PasswordResetTokenId")),
            UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
            TokenHash = reader.GetString(reader.GetOrdinal("TokenHash")),
            ExpiresAt = reader.GetDateTime(reader.GetOrdinal("ExpiresAt")),
            UsedAt = reader.IsDBNull(reader.GetOrdinal("UsedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("UsedAt")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
            FailedAttempts = reader.GetInt32(reader.GetOrdinal("FailedAttempts")),
            VerifiedAt = reader.IsDBNull(reader.GetOrdinal("VerifiedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("VerifiedAt")),
            ResetAuthTokenHash = reader.IsDBNull(reader.GetOrdinal("ResetAuthTokenHash")) ? null : reader.GetString(reader.GetOrdinal("ResetAuthTokenHash")),
            ResetAuthTokenExpiresAt = reader.IsDBNull(reader.GetOrdinal("ResetAuthTokenExpiresAt")) ? null : reader.GetDateTime(reader.GetOrdinal("ResetAuthTokenExpiresAt"))
        };
    }

    public async Task RecordFailedOtpAttemptAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long tokenId,
        int failedAttempts,
        DateTime? invalidateAtUtc,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
UPDATE dbo.PasswordResetTokens
SET FailedAttempts = @FailedAttempts,
    UsedAt = @InvalidateAtUtc
WHERE PasswordResetTokenId = @PasswordResetTokenId
  AND UsedAt IS NULL
  AND VerifiedAt IS NULL", connection, transaction);

        command.Parameters.AddWithValue("@FailedAttempts", failedAttempts);
        command.Parameters.AddWithValue("@InvalidateAtUtc", (object?)invalidateAtUtc ?? DBNull.Value);
        command.Parameters.AddWithValue("@PasswordResetTokenId", tokenId);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> MarkOtpVerifiedAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long tokenId,
        DateTime verifiedAtUtc,
        string resetAuthTokenHash,
        DateTime resetAuthTokenExpiresAtUtc,
        int maxOtpAttempts,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
UPDATE dbo.PasswordResetTokens
SET VerifiedAt = @VerifiedAtUtc,
    ResetAuthTokenHash = @ResetAuthTokenHash,
    ResetAuthTokenExpiresAt = @ResetAuthTokenExpiresAt
WHERE PasswordResetTokenId = @PasswordResetTokenId
  AND UsedAt IS NULL
  AND VerifiedAt IS NULL
  AND ExpiresAt > @VerifiedAtUtc
  AND FailedAttempts < @MaxOtpAttempts", connection, transaction);

        command.Parameters.AddWithValue("@VerifiedAtUtc", verifiedAtUtc);
        command.Parameters.AddWithValue("@ResetAuthTokenHash", resetAuthTokenHash);
        command.Parameters.AddWithValue("@ResetAuthTokenExpiresAt", resetAuthTokenExpiresAtUtc);
        command.Parameters.AddWithValue("@PasswordResetTokenId", tokenId);
        command.Parameters.AddWithValue("@MaxOtpAttempts", maxOtpAttempts);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task InvalidateOtherActiveTokensAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int userId,
        long keepTokenId,
        DateTime usedAtUtc,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
UPDATE dbo.PasswordResetTokens
SET UsedAt = @UsedAtUtc,
    ResetAuthTokenHash = NULL,
    ResetAuthTokenExpiresAt = NULL
WHERE UserId = @UserId
  AND PasswordResetTokenId <> @KeepTokenId
  AND UsedAt IS NULL", connection, transaction);

        command.Parameters.AddWithValue("@UsedAtUtc", usedAtUtc);
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@KeepTokenId", keepTokenId);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int?> ConsumeResetAuthorizationAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string resetAuthTokenHash,
        string normalizedEmail,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
UPDATE prt
SET prt.UsedAt = @NowUtc,
    prt.ResetAuthTokenHash = NULL,
    prt.ResetAuthTokenExpiresAt = NULL
OUTPUT INSERTED.UserId
FROM dbo.PasswordResetTokens AS prt
INNER JOIN dbo.AppUsers AS u ON u.UserId = prt.UserId
WHERE prt.ResetAuthTokenHash = @ResetAuthTokenHash
  AND prt.UsedAt IS NULL
  AND prt.VerifiedAt IS NOT NULL
  AND prt.ResetAuthTokenExpiresAt > @NowUtc
  AND u.NormalizedEmail = @NormalizedEmail
  AND u.IsActive = 1
  AND u.IsDeleted = 0", connection, transaction);

        command.Parameters.AddWithValue("@NowUtc", nowUtc);
        command.Parameters.AddWithValue("@ResetAuthTokenHash", resetAuthTokenHash);
        command.Parameters.AddWithValue("@NormalizedEmail", normalizedEmail);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        if (result == null || result == DBNull.Value)
        {
            return null;
        }

        return Convert.ToInt32(result);
    }

    public async Task<AppUser?> GetUserByIdForUpdateAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int userId,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
SELECT
    UserId,
    FullName,
    UserName,
    NormalizedUserName,
    Email,
    NormalizedEmail,
    Phone,
    PasswordHash,
    SecurityStamp,
    IsEmailConfirmed,
    IsActive,
    IsDeleted,
    AccessFailedCount,
    LockoutEnd,
    LockoutEnabled,
    LastLoginAt,
    CreatedAt,
    CreatedBy,
    ModifiedAt,
    ModifiedBy
FROM dbo.AppUsers WITH (UPDLOCK, HOLDLOCK)
WHERE UserId = @UserId", connection, transaction);

        command.Parameters.AddWithValue("@UserId", userId);

        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new AppUser
        {
            UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
            FullName = reader.GetString(reader.GetOrdinal("FullName")),
            UserName = reader.GetString(reader.GetOrdinal("UserName")),
            NormalizedUserName = reader.GetString(reader.GetOrdinal("NormalizedUserName")),
            Email = reader.GetString(reader.GetOrdinal("Email")),
            NormalizedEmail = reader.GetString(reader.GetOrdinal("NormalizedEmail")),
            Phone = reader.IsDBNull(reader.GetOrdinal("Phone")) ? null : reader.GetString(reader.GetOrdinal("Phone")),
            PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
            SecurityStamp = reader.GetGuid(reader.GetOrdinal("SecurityStamp")),
            IsEmailConfirmed = reader.GetBoolean(reader.GetOrdinal("IsEmailConfirmed")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            IsDeleted = reader.GetBoolean(reader.GetOrdinal("IsDeleted")),
            AccessFailedCount = reader.GetInt32(reader.GetOrdinal("AccessFailedCount")),
            LockoutEnd = reader.IsDBNull(reader.GetOrdinal("LockoutEnd")) ? null : reader.GetDateTime(reader.GetOrdinal("LockoutEnd")),
            LockoutEnabled = reader.GetBoolean(reader.GetOrdinal("LockoutEnabled")),
            LastLoginAt = reader.IsDBNull(reader.GetOrdinal("LastLoginAt")) ? null : reader.GetDateTime(reader.GetOrdinal("LastLoginAt")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
            CreatedBy = reader.IsDBNull(reader.GetOrdinal("CreatedBy")) ? null : reader.GetInt32(reader.GetOrdinal("CreatedBy")),
            ModifiedAt = reader.IsDBNull(reader.GetOrdinal("ModifiedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("ModifiedAt")),
            ModifiedBy = reader.IsDBNull(reader.GetOrdinal("ModifiedBy")) ? null : reader.GetInt32(reader.GetOrdinal("ModifiedBy"))
        };
    }

    public async Task UpdatePasswordAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int userId,
        string passwordHash,
        DateTime modifiedAtUtc,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
UPDATE dbo.AppUsers
SET PasswordHash = @PasswordHash,
    SecurityStamp = NEWID(),
    AccessFailedCount = 0,
    LockoutEnd = NULL,
    ModifiedAt = @ModifiedAtUtc
WHERE UserId = @UserId", connection, transaction);

        command.Parameters.AddWithValue("@PasswordHash", passwordHash);
        command.Parameters.AddWithValue("@ModifiedAtUtc", modifiedAtUtc);
        command.Parameters.AddWithValue("@UserId", userId);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task MarkAllTokensUsedAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int userId,
        DateTime usedAtUtc,
        CancellationToken cancellationToken)
    {
        using var command = new SqlCommand(@"
UPDATE dbo.PasswordResetTokens
SET UsedAt = @UsedAtUtc,
    ResetAuthTokenHash = NULL,
    ResetAuthTokenExpiresAt = NULL
WHERE UserId = @UserId
  AND UsedAt IS NULL", connection, transaction);

        command.Parameters.AddWithValue("@UsedAtUtc", usedAtUtc);
        command.Parameters.AddWithValue("@UserId", userId);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task InsertAuditLogAsync(
        int? userId,
        string tableName,
        string? recordId,
        string actionType,
        string? newValue,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync(cancellationToken);

        var safeIpAddress = string.IsNullOrWhiteSpace(ipAddress) || ipAddress.Length <= 90
            ? ipAddress
            : ipAddress[..90];

        using var command = new SqlCommand(@"
INSERT INTO dbo.AuditLogs
(
    UserId,
    TableName,
    RecordId,
    ActionType,
    OldValue,
    NewValue,
    IpAddress,
    ActionDate
)
VALUES
(
    @UserId,
    @TableName,
    @RecordId,
    @ActionType,
    NULL,
    @NewValue,
    @IpAddress,
    SYSUTCDATETIME()
)", connection);

        command.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);
        command.Parameters.AddWithValue("@TableName", tableName);
        command.Parameters.AddWithValue("@RecordId", (object?)recordId ?? DBNull.Value);
        command.Parameters.AddWithValue("@ActionType", actionType);
        command.Parameters.AddWithValue("@NewValue", (object?)newValue ?? DBNull.Value);
        command.Parameters.AddWithValue("@IpAddress", (object?)safeIpAddress ?? DBNull.Value);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
