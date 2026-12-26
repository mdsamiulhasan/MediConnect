using MediConnect.API.Data;
using MediConnect.API.Models.Authentication;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authentication;

public class RefreshTokenRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public RefreshTokenRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task CreateRefreshTokenAsync(RefreshToken refreshToken, SqlTransaction? transaction = null)
    {
        SqlConnection connection;
        SqlTransaction? localTransaction = null;

        if (transaction == null)
        {
            connection = _connectionFactory.GetConnection();
            await connection.OpenAsync();
            localTransaction = (SqlTransaction)await connection.BeginTransactionAsync();
        }
        else
        {
            connection = transaction.Connection!;
        }

        try
        {
            using var command = new SqlCommand(@"
INSERT INTO dbo.RefreshTokens
(
    UserId,
    TokenHash,
    ExpiresAt,
    CreatedAt,
    RevokedAt,
    ReplacedByTokenHash,
    CreatedByIp,
    RevokedByIp
)
VALUES
(
    @UserId,
    @TokenHash,
    @ExpiresAt,
    @CreatedAt,
    @RevokedAt,
    @ReplacedByTokenHash,
    @CreatedByIp,
    @RevokedByIp
)", connection, transaction ?? localTransaction);

            command.Parameters.AddWithValue("@UserId", refreshToken.UserId);
            command.Parameters.AddWithValue("@TokenHash", refreshToken.TokenHash);
            command.Parameters.AddWithValue("@ExpiresAt", refreshToken.ExpiresAt);
            command.Parameters.AddWithValue("@CreatedAt", refreshToken.CreatedAt);
            command.Parameters.AddWithValue("@RevokedAt", (object?)refreshToken.RevokedAt ?? DBNull.Value);
            command.Parameters.AddWithValue("@ReplacedByTokenHash", (object?)refreshToken.ReplacedByTokenHash ?? DBNull.Value);
            command.Parameters.AddWithValue("@CreatedByIp", (object?)refreshToken.CreatedByIp ?? DBNull.Value);
            command.Parameters.AddWithValue("@RevokedByIp", (object?)refreshToken.RevokedByIp ?? DBNull.Value);

            await command.ExecuteNonQueryAsync();

            if (localTransaction != null)
            {
                await localTransaction.CommitAsync();
            }
        }
        catch
        {
            if (localTransaction != null)
            {
                await localTransaction.RollbackAsync();
            }

            throw;
        }
        finally
        {
            if (localTransaction != null)
            {
                connection.Dispose();
            }
        }
    }

    public async Task<RefreshToken?> TryConsumeRefreshTokenAsync(
        string tokenHash,
        string? revokedByIp,
        SqlTransaction? transaction = null)
    {
        SqlConnection connection;
        SqlTransaction? localTransaction = null;

        if (transaction == null)
        {
            connection = _connectionFactory.GetConnection();
            await connection.OpenAsync();
            localTransaction = (SqlTransaction)await connection.BeginTransactionAsync();
        }
        else
        {
            connection = transaction.Connection!;
        }

        try
        {
            using var command = new SqlCommand(@"
UPDATE dbo.RefreshTokens
SET RevokedAt = SYSUTCDATETIME(),
    RevokedByIp = @RevokedByIp
OUTPUT
    INSERTED.RefreshTokenId,
    INSERTED.UserId,
    INSERTED.TokenHash,
    INSERTED.ExpiresAt,
    INSERTED.CreatedAt,
    INSERTED.RevokedAt,
    INSERTED.ReplacedByTokenHash,
    INSERTED.CreatedByIp,
    INSERTED.RevokedByIp
WHERE TokenHash = @TokenHash
  AND RevokedAt IS NULL
  AND ExpiresAt > SYSUTCDATETIME();", connection, transaction ?? localTransaction);

            command.Parameters.AddWithValue("@TokenHash", tokenHash);
            command.Parameters.AddWithValue("@RevokedByIp", (object?)revokedByIp ?? DBNull.Value);

            using var reader = await command.ExecuteReaderAsync();
            RefreshToken? token = null;

            if (await reader.ReadAsync())
            {
                token = MapRefreshToken(reader);
            }

            if (localTransaction != null)
            {
                await localTransaction.CommitAsync();
            }

            return token;
        }
        catch
        {
            if (localTransaction != null)
            {
                await localTransaction.RollbackAsync();
            }

            throw;
        }
        finally
        {
            if (localTransaction != null)
            {
                connection.Dispose();
            }
        }
    }

    public async Task UpdateReplacedByTokenHashAsync(
        long refreshTokenId,
        string replacedByTokenHash,
        SqlTransaction? transaction = null)
    {
        SqlConnection connection;
        SqlTransaction? localTransaction = null;

        if (transaction == null)
        {
            connection = _connectionFactory.GetConnection();
            await connection.OpenAsync();
            localTransaction = (SqlTransaction)await connection.BeginTransactionAsync();
        }
        else
        {
            connection = transaction.Connection!;
        }

        try
        {
            using var command = new SqlCommand(@"
UPDATE dbo.RefreshTokens
SET ReplacedByTokenHash = @ReplacedByTokenHash
WHERE RefreshTokenId = @RefreshTokenId", connection, transaction ?? localTransaction);

            command.Parameters.AddWithValue("@ReplacedByTokenHash", replacedByTokenHash);
            command.Parameters.AddWithValue("@RefreshTokenId", refreshTokenId);

            await command.ExecuteNonQueryAsync();

            if (localTransaction != null)
            {
                await localTransaction.CommitAsync();
            }
        }
        catch
        {
            if (localTransaction != null)
            {
                await localTransaction.RollbackAsync();
            }

            throw;
        }
        finally
        {
            if (localTransaction != null)
            {
                connection.Dispose();
            }
        }
    }

    public async Task RevokeAllActiveTokensAsync(
        int userId,
        string? revokedByIp,
        SqlTransaction? transaction = null)
    {
        SqlConnection connection;
        SqlTransaction? localTransaction = null;

        if (transaction == null)
        {
            connection = _connectionFactory.GetConnection();
            await connection.OpenAsync();
            localTransaction = (SqlTransaction)await connection.BeginTransactionAsync();
        }
        else
        {
            connection = transaction.Connection!;
        }

        try
        {
            using var command = new SqlCommand(@"
UPDATE dbo.RefreshTokens
SET RevokedAt = SYSUTCDATETIME(),
    RevokedByIp = @RevokedByIp
WHERE UserId = @UserId
  AND RevokedAt IS NULL", connection, transaction ?? localTransaction);

            command.Parameters.AddWithValue("@UserId", userId);
            command.Parameters.AddWithValue("@RevokedByIp", (object?)revokedByIp ?? DBNull.Value);

            await command.ExecuteNonQueryAsync();

            if (localTransaction != null)
            {
                await localTransaction.CommitAsync();
            }
        }
        catch
        {
            if (localTransaction != null)
            {
                await localTransaction.RollbackAsync();
            }

            throw;
        }
        finally
        {
            if (localTransaction != null)
            {
                connection.Dispose();
            }
        }
    }

    private static RefreshToken MapRefreshToken(SqlDataReader reader)
    {
        return new RefreshToken
        {
            RefreshTokenId = reader.GetInt64(reader.GetOrdinal("RefreshTokenId")),
            UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
            TokenHash = reader.GetString(reader.GetOrdinal("TokenHash")),
            ExpiresAt = reader.GetDateTime(reader.GetOrdinal("ExpiresAt")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
            RevokedAt = reader.IsDBNull(reader.GetOrdinal("RevokedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("RevokedAt")),
            ReplacedByTokenHash = reader.IsDBNull(reader.GetOrdinal("ReplacedByTokenHash")) ? null : reader.GetString(reader.GetOrdinal("ReplacedByTokenHash")),
            CreatedByIp = reader.IsDBNull(reader.GetOrdinal("CreatedByIp")) ? null : reader.GetString(reader.GetOrdinal("CreatedByIp")),
            RevokedByIp = reader.IsDBNull(reader.GetOrdinal("RevokedByIp")) ? null : reader.GetString(reader.GetOrdinal("RevokedByIp"))
        };
    }
}