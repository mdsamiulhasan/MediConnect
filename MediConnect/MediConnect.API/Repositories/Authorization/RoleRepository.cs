using MediConnect.API.Data;
using MediConnect.API.Models.Authorization;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authorization;

public class RoleRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public RoleRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<Role>> GetAllAsync(bool includeInactive = false)
    {
        var roles = new List<Role>();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        var sql = @"
SELECT RoleId, RoleName, NormalizedRoleName, Description, IsSystemRole, IsActive, CreatedAt
FROM dbo.Roles";

        if (!includeInactive)
        {
            sql += " WHERE IsActive = 1";
        }

        sql += " ORDER BY RoleName";

        using var command = new SqlCommand(sql, connection);
        using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            roles.Add(MapRole(reader));
        }

        return roles;
    }

    public async Task<Role?> GetByIdAsync(int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT RoleId, RoleName, NormalizedRoleName, Description, IsSystemRole, IsActive, CreatedAt
FROM dbo.Roles
WHERE RoleId = @RoleId", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return MapRole(reader);
    }

    public async Task<Role?> GetByNormalizedNameAsync(string normalizedRoleName)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT RoleId, RoleName, NormalizedRoleName, Description, IsSystemRole, IsActive, CreatedAt
FROM dbo.Roles
WHERE NormalizedRoleName = @NormalizedRoleName", connection);

        command.Parameters.AddWithValue("@NormalizedRoleName", normalizedRoleName);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return MapRole(reader);
    }

    public async Task<int> CreateAsync(Role role)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.Roles
(
    RoleName,
    NormalizedRoleName,
    Description,
    IsSystemRole,
    IsActive,
    CreatedAt
)
OUTPUT INSERTED.RoleId
VALUES
(
    @RoleName,
    @NormalizedRoleName,
    @Description,
    @IsSystemRole,
    @IsActive,
    @CreatedAt
)", connection);

        command.Parameters.AddWithValue("@RoleName", role.RoleName);
        command.Parameters.AddWithValue("@NormalizedRoleName", role.NormalizedRoleName);
        command.Parameters.AddWithValue("@Description", (object?)role.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsSystemRole", role.IsSystemRole);
        command.Parameters.AddWithValue("@IsActive", role.IsActive);
        command.Parameters.AddWithValue("@CreatedAt", role.CreatedAt);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<bool> UpdateAsync(Role role)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.Roles
SET RoleName = @RoleName,
    NormalizedRoleName = @NormalizedRoleName,
    Description = @Description,
    IsActive = @IsActive
WHERE RoleId = @RoleId", connection);

        command.Parameters.AddWithValue("@RoleName", role.RoleName);
        command.Parameters.AddWithValue("@NormalizedRoleName", role.NormalizedRoleName);
        command.Parameters.AddWithValue("@Description", (object?)role.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsActive", role.IsActive);
        command.Parameters.AddWithValue("@RoleId", role.RoleId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> SetStatusAsync(int roleId, bool isActive)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.Roles
SET IsActive = @IsActive
WHERE RoleId = @RoleId", connection);

        command.Parameters.AddWithValue("@IsActive", isActive);
        command.Parameters.AddWithValue("@RoleId", roleId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
DELETE FROM dbo.Roles
WHERE RoleId = @RoleId", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> IsSystemRoleAsync(int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT IsSystemRole
FROM dbo.Roles
WHERE RoleId = @RoleId", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);

        var result = await command.ExecuteScalarAsync();
        if (result == null || result == DBNull.Value)
        {
            return false;
        }

        return Convert.ToBoolean(result);
    }

    public async Task<bool> HasDependenciesAsync(int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT
    CASE WHEN EXISTS (SELECT 1 FROM dbo.UserRoles WHERE RoleId = @RoleId) THEN 1 ELSE 0 END
  + CASE WHEN EXISTS (SELECT 1 FROM dbo.RolePermissions WHERE RoleId = @RoleId) THEN 1 ELSE 0 END
  + CASE WHEN EXISTS (SELECT 1 FROM dbo.RoleMenuPermissions WHERE RoleId = @RoleId) THEN 1 ELSE 0 END
  + CASE WHEN EXISTS (SELECT 1 FROM dbo.ContentAccessRoles WHERE RoleId = @RoleId) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) > 0;
    }

    private static Role MapRole(SqlDataReader reader)
    {
        return new Role
        {
            RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
            RoleName = reader.GetString(reader.GetOrdinal("RoleName")),
            NormalizedRoleName = reader.GetString(reader.GetOrdinal("NormalizedRoleName")),
            Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
            IsSystemRole = reader.GetBoolean(reader.GetOrdinal("IsSystemRole")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
        };
    }
}