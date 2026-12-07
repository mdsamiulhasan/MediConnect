using MediConnect.API.Data;
using MediConnect.API.Models.Authorization;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authorization;

public class PermissionRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public PermissionRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<Permission>> GetAllAsync(bool includeInactive = false)
    {
        var permissions = new List<Permission>();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        var sql = @"
SELECT PermissionId, PermissionName, PermissionCode, ModuleName, Description, IsActive
FROM dbo.Permissions";

        if (!includeInactive)
        {
            sql += " WHERE IsActive = 1";
        }

        sql += " ORDER BY ModuleName, PermissionName";

        using var command = new SqlCommand(sql, connection);
        using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            permissions.Add(MapPermission(reader));
        }

        return permissions;
    }

    public async Task<Permission?> GetByIdAsync(int permissionId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT PermissionId, PermissionName, PermissionCode, ModuleName, Description, IsActive
FROM dbo.Permissions
WHERE PermissionId = @PermissionId", connection);

        command.Parameters.AddWithValue("@PermissionId", permissionId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return MapPermission(reader);
    }

    public async Task<Permission?> GetByCodeAsync(string permissionCode)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT PermissionId, PermissionName, PermissionCode, ModuleName, Description, IsActive
FROM dbo.Permissions
WHERE PermissionCode = @PermissionCode", connection);

        command.Parameters.AddWithValue("@PermissionCode", permissionCode);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return MapPermission(reader);
    }

    public async Task<int> CreateAsync(Permission permission)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.Permissions
(
    PermissionName,
    PermissionCode,
    ModuleName,
    Description,
    IsActive
)
OUTPUT INSERTED.PermissionId
VALUES
(
    @PermissionName,
    @PermissionCode,
    @ModuleName,
    @Description,
    @IsActive
)", connection);

        command.Parameters.AddWithValue("@PermissionName", permission.PermissionName);
        command.Parameters.AddWithValue("@PermissionCode", permission.PermissionCode);
        command.Parameters.AddWithValue("@ModuleName", permission.ModuleName);
        command.Parameters.AddWithValue("@Description", (object?)permission.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsActive", permission.IsActive);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<bool> UpdateAsync(Permission permission)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.Permissions
SET PermissionName = @PermissionName,
    PermissionCode = @PermissionCode,
    ModuleName = @ModuleName,
    Description = @Description,
    IsActive = @IsActive
WHERE PermissionId = @PermissionId", connection);

        command.Parameters.AddWithValue("@PermissionName", permission.PermissionName);
        command.Parameters.AddWithValue("@PermissionCode", permission.PermissionCode);
        command.Parameters.AddWithValue("@ModuleName", permission.ModuleName);
        command.Parameters.AddWithValue("@Description", (object?)permission.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsActive", permission.IsActive);
        command.Parameters.AddWithValue("@PermissionId", permission.PermissionId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> SetStatusAsync(int permissionId, bool isActive)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.Permissions
SET IsActive = @IsActive
WHERE PermissionId = @PermissionId", connection);

        command.Parameters.AddWithValue("@IsActive", isActive);
        command.Parameters.AddWithValue("@PermissionId", permissionId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(int permissionId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
DELETE FROM dbo.Permissions
WHERE PermissionId = @PermissionId", connection);

        command.Parameters.AddWithValue("@PermissionId", permissionId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> IsAssignedToRoleAsync(int permissionId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.RolePermissions
    WHERE PermissionId = @PermissionId
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@PermissionId", permissionId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    private static Permission MapPermission(SqlDataReader reader)
    {
        return new Permission
        {
            PermissionId = reader.GetInt32(reader.GetOrdinal("PermissionId")),
            PermissionName = reader.GetString(reader.GetOrdinal("PermissionName")),
            PermissionCode = reader.GetString(reader.GetOrdinal("PermissionCode")),
            ModuleName = reader.GetString(reader.GetOrdinal("ModuleName")),
            Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
        };
    }
}