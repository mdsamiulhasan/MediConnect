using MediConnect.API.Data;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authorization;

public class RolePermissionRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public RolePermissionRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<RolePermissionDetailVM>> GetByRoleIdAsync(int roleId)
    {
        var permissions = new List<RolePermissionDetailVM>();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT
    rp.RolePermissionId,
    rp.RoleId,
    p.PermissionId,
    p.PermissionName,
    p.PermissionCode,
    p.ModuleName,
    rp.IsAllowed,
    rp.GrantedAt,
    rp.GrantedBy
FROM dbo.RolePermissions rp
INNER JOIN dbo.Permissions p ON p.PermissionId = rp.PermissionId
WHERE rp.RoleId = @RoleId
ORDER BY p.ModuleName, p.PermissionName", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            permissions.Add(new RolePermissionDetailVM
            {
                RolePermissionId = reader.GetInt32(reader.GetOrdinal("RolePermissionId")),
                RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
                PermissionId = reader.GetInt32(reader.GetOrdinal("PermissionId")),
                PermissionName = reader.GetString(reader.GetOrdinal("PermissionName")),
                PermissionCode = reader.GetString(reader.GetOrdinal("PermissionCode")),
                ModuleName = reader.GetString(reader.GetOrdinal("ModuleName")),
                IsAllowed = reader.GetBoolean(reader.GetOrdinal("IsAllowed")),
                GrantedAt = reader.GetDateTime(reader.GetOrdinal("GrantedAt")),
                GrantedBy = reader.IsDBNull(reader.GetOrdinal("GrantedBy")) ? null : reader.GetInt32(reader.GetOrdinal("GrantedBy"))
            });
        }

        return permissions;
    }

    public async Task<bool> ExistsAsync(int roleId, int permissionId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.RolePermissions
    WHERE RoleId = @RoleId
      AND PermissionId = @PermissionId
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@PermissionId", permissionId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task AssignAsync(int roleId, int permissionId, bool isAllowed, int? grantedBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.RolePermissions
(
    RoleId,
    PermissionId,
    IsAllowed,
    GrantedAt,
    GrantedBy
)
VALUES
(
    @RoleId,
    @PermissionId,
    @IsAllowed,
    SYSUTCDATETIME(),
    @GrantedBy
)", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@PermissionId", permissionId);
        command.Parameters.AddWithValue("@IsAllowed", isAllowed);
        command.Parameters.AddWithValue("@GrantedBy", (object?)grantedBy ?? DBNull.Value);

        await command.ExecuteNonQueryAsync();
    }

    public async Task<bool> UpdateAllowedAsync(int roleId, int permissionId, bool isAllowed)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.RolePermissions
SET IsAllowed = @IsAllowed
WHERE RoleId = @RoleId
  AND PermissionId = @PermissionId", connection);

        command.Parameters.AddWithValue("@IsAllowed", isAllowed);
        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@PermissionId", permissionId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> RemoveAsync(int roleId, int permissionId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
DELETE FROM dbo.RolePermissions
WHERE RoleId = @RoleId
  AND PermissionId = @PermissionId", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@PermissionId", permissionId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task BulkAssignAsync(int roleId, List<int> permissionIds, bool isAllowed, int? grantedBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        try
        {
            foreach (var permissionId in permissionIds.Distinct())
            {
                if (await ExistsAsync(roleId, permissionId, transaction))
                {
                    using var updateCommand = new SqlCommand(@"
UPDATE dbo.RolePermissions
SET IsAllowed = @IsAllowed
WHERE RoleId = @RoleId
  AND PermissionId = @PermissionId", connection, transaction);

                    updateCommand.Parameters.AddWithValue("@IsAllowed", isAllowed);
                    updateCommand.Parameters.AddWithValue("@RoleId", roleId);
                    updateCommand.Parameters.AddWithValue("@PermissionId", permissionId);

                    await updateCommand.ExecuteNonQueryAsync();
                }
                else
                {
                    using var insertCommand = new SqlCommand(@"
INSERT INTO dbo.RolePermissions
(
    RoleId,
    PermissionId,
    IsAllowed,
    GrantedAt,
    GrantedBy
)
VALUES
(
    @RoleId,
    @PermissionId,
    @IsAllowed,
    SYSUTCDATETIME(),
    @GrantedBy
)", connection, transaction);

                    insertCommand.Parameters.AddWithValue("@RoleId", roleId);
                    insertCommand.Parameters.AddWithValue("@PermissionId", permissionId);
                    insertCommand.Parameters.AddWithValue("@IsAllowed", isAllowed);
                    insertCommand.Parameters.AddWithValue("@GrantedBy", (object?)grantedBy ?? DBNull.Value);

                    await insertCommand.ExecuteNonQueryAsync();
                }
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private async Task<bool> ExistsAsync(int roleId, int permissionId, SqlTransaction transaction)
    {
        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.RolePermissions
    WHERE RoleId = @RoleId
      AND PermissionId = @PermissionId
) THEN 1 ELSE 0 END", transaction.Connection!, transaction);

        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@PermissionId", permissionId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }
}