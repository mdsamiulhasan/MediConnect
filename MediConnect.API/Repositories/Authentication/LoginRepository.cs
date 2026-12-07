using MediConnect.API.Data;
using MediConnect.API.Models.Authentication;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authentication;

public class LoginRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public LoginRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<AppUser?> GetUserByUserNameOrEmailAsync(string normalizedIdentifier)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT TOP 1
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
FROM dbo.AppUsers
WHERE NormalizedUserName = @Identifier
   OR NormalizedEmail = @Identifier
ORDER BY UserId", connection);

        command.Parameters.AddWithValue("@Identifier", normalizedIdentifier);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return MapAppUser(reader);
    }

    public async Task<AppUser?> GetUserByIdAsync(int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT TOP 1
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
FROM dbo.AppUsers
WHERE UserId = @UserId", connection);

        command.Parameters.AddWithValue("@UserId", userId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return MapAppUser(reader);
    }

    public async Task<List<string>> GetUserRolesAsync(int userId)
    {
        var roles = new List<string>();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT r.RoleName
FROM dbo.UserRoles ur
INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
WHERE ur.UserId = @UserId
  AND r.IsActive = 1", connection);

        command.Parameters.AddWithValue("@UserId", userId);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            roles.Add(reader.GetString(0));
        }

        return roles;
    }

    public async Task<(int AccessFailedCount, DateTime? LockoutEnd)> RecordFailedLoginAsync(
        int userId,
        int maxFailedAttempts,
        int lockoutMinutes)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        try
        {
            int accessFailedCount;
            DateTime? lockoutEnd;
            bool lockoutEnabled;

            using (var selectCommand = new SqlCommand(@"
SELECT AccessFailedCount, LockoutEnd, LockoutEnabled
FROM dbo.AppUsers WITH (UPDLOCK, HOLDLOCK)
WHERE UserId = @UserId", connection, transaction))
            {
                selectCommand.Parameters.AddWithValue("@UserId", userId);

                using var reader = await selectCommand.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    await transaction.RollbackAsync();
                    throw new InvalidOperationException("User not found.");
                }

                accessFailedCount = reader.GetInt32(0);
                lockoutEnd = reader.IsDBNull(1) ? null : reader.GetDateTime(1);
                lockoutEnabled = reader.GetBoolean(2);
            }

            int newAccessFailedCount;
            DateTime? newLockoutEnd;

            var isCurrentlyLocked = lockoutEnabled
                && lockoutEnd.HasValue
                && lockoutEnd.Value > DateTime.UtcNow;

            if (isCurrentlyLocked)
            {
                newAccessFailedCount = accessFailedCount;
                newLockoutEnd = lockoutEnd;
            }
            else
            {
                var baseCount = lockoutEnabled
                    && lockoutEnd.HasValue
                    && lockoutEnd.Value <= DateTime.UtcNow
                    ? 0
                    : accessFailedCount;

                newAccessFailedCount = baseCount + 1;

                newLockoutEnd = lockoutEnabled && newAccessFailedCount >= maxFailedAttempts
                    ? DateTime.UtcNow.AddMinutes(lockoutMinutes)
                    : null;
            }

            using (var updateCommand = new SqlCommand(@"
UPDATE dbo.AppUsers
SET AccessFailedCount = @AccessFailedCount,
    LockoutEnd = @LockoutEnd
WHERE UserId = @UserId", connection, transaction))
            {
                updateCommand.Parameters.AddWithValue("@AccessFailedCount", newAccessFailedCount);
                updateCommand.Parameters.AddWithValue("@LockoutEnd", (object?)newLockoutEnd ?? DBNull.Value);
                updateCommand.Parameters.AddWithValue("@UserId", userId);

                await updateCommand.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();

            return (newAccessFailedCount, newLockoutEnd);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task ResetFailedLoginAsync(int userId, DateTime loginAt)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.AppUsers
SET AccessFailedCount = 0,
    LockoutEnd = NULL,
    LastLoginAt = @LastLoginAt
WHERE UserId = @UserId", connection);

        command.Parameters.AddWithValue("@LastLoginAt", loginAt);
        command.Parameters.AddWithValue("@UserId", userId);

        await command.ExecuteNonQueryAsync();
    }

    public async Task UpdatePasswordHashAsync(int userId, string passwordHash)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.AppUsers
SET PasswordHash = @PasswordHash,
    ModifiedAt = @ModifiedAt
WHERE UserId = @UserId", connection);

        command.Parameters.AddWithValue("@PasswordHash", passwordHash);
        command.Parameters.AddWithValue("@ModifiedAt", DateTime.UtcNow);
        command.Parameters.AddWithValue("@UserId", userId);

        await command.ExecuteNonQueryAsync();
    }

    public async Task InsertLoginHistoryAsync(LoginHistory loginHistory)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.LoginHistories
(
    UserId,
    UserName,
    LoginAt,
    LogoutAt,
    IpAddress,
    UserAgent,
    IsSuccessful,
    FailureReason
)
VALUES
(
    @UserId,
    @UserName,
    @LoginAt,
    @LogoutAt,
    @IpAddress,
    @UserAgent,
    @IsSuccessful,
    @FailureReason
)", connection);

        command.Parameters.AddWithValue("@UserId", (object?)loginHistory.UserId ?? DBNull.Value);
        command.Parameters.AddWithValue("@UserName", (object?)loginHistory.UserName ?? DBNull.Value);
        command.Parameters.AddWithValue("@LoginAt", loginHistory.LoginAt);
        command.Parameters.AddWithValue("@LogoutAt", (object?)loginHistory.LogoutAt ?? DBNull.Value);
        command.Parameters.AddWithValue("@IpAddress", (object?)loginHistory.IpAddress ?? DBNull.Value);
        command.Parameters.AddWithValue("@UserAgent", (object?)loginHistory.UserAgent ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsSuccessful", loginHistory.IsSuccessful);
        command.Parameters.AddWithValue("@FailureReason", (object?)loginHistory.FailureReason ?? DBNull.Value);

        await command.ExecuteNonQueryAsync();
    }

    private static AppUser MapAppUser(SqlDataReader reader)
    {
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
}