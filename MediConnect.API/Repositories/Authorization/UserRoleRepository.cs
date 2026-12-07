using MediConnect.API.Data;
using MediConnect.API.Models.Authorization;
using Microsoft.Data.SqlClient;
using System.Data;

namespace MediConnect.API.Repositories.Authorization;

public class UserRoleRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public UserRoleRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<Role>> GetUserRolesAsync(int userId)
    {
        var roles = new List<Role>();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT r.RoleId, r.RoleName, r.NormalizedRoleName, r.Description, r.IsSystemRole, r.IsActive, r.CreatedAt
FROM dbo.UserRoles ur
INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
WHERE ur.UserId = @UserId
ORDER BY r.RoleName", connection);

        command.Parameters.AddWithValue("@UserId", userId);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            roles.Add(new Role
            {
                RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
                RoleName = reader.GetString(reader.GetOrdinal("RoleName")),
                NormalizedRoleName = reader.GetString(reader.GetOrdinal("NormalizedRoleName")),
                Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
                IsSystemRole = reader.GetBoolean(reader.GetOrdinal("IsSystemRole")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
            });
        }

        return roles;
    }

    public async Task<bool> ExistsAsync(int userId, int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.UserRoles
    WHERE UserId = @UserId
      AND RoleId = @RoleId
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@RoleId", roleId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task<bool> UserExistsAsync(int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.AppUsers
    WHERE UserId = @UserId
      AND IsActive = 1
      AND IsDeleted = 0
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@UserId", userId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task<bool> RoleExistsAsync(int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.Roles
    WHERE RoleId = @RoleId
      AND IsActive = 1
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task<int> CountActiveSuperAdminsAsync()
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT COUNT(DISTINCT ur.UserId)
FROM dbo.UserRoles ur
INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
INNER JOIN dbo.AppUsers u ON u.UserId = ur.UserId
WHERE r.NormalizedRoleName = N'SUPERADMIN'
  AND r.IsActive = 1
  AND u.IsActive = 1
  AND u.IsDeleted = 0", connection);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task AssignAsync(int userId, int roleId, int? assignedBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.UserRoles
(
    UserId,
    RoleId,
    AssignedBy
)
VALUES
(
    @UserId,
    @RoleId,
    @AssignedBy
)", connection);

        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@AssignedBy", (object?)assignedBy ?? DBNull.Value);

        await command.ExecuteNonQueryAsync();
    }

    public async Task<(bool Success, string Message)> RemoveAsync(int userId, int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable);

        try
        {
            string? normalizedRoleName = null;

            using (var roleCommand = new SqlCommand(@"
SELECT NormalizedRoleName
FROM dbo.Roles
WHERE RoleId = @RoleId", connection, transaction))
            {
                roleCommand.Parameters.AddWithValue("@RoleId", roleId);
                var result = await roleCommand.ExecuteScalarAsync();
                normalizedRoleName = result == null || result == DBNull.Value
                    ? null
                    : Convert.ToString(result);
            }

            if (normalizedRoleName == "SUPERADMIN")
            {
                int activeSuperAdmins;
                bool userHasSuperAdmin;

                using (var countCommand = new SqlCommand(@"
SELECT COUNT(DISTINCT ur.UserId)
FROM dbo.UserRoles ur WITH (UPDLOCK, HOLDLOCK)
INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
INNER JOIN dbo.AppUsers u ON u.UserId = ur.UserId
WHERE r.NormalizedRoleName = N'SUPERADMIN'
  AND r.IsActive = 1
  AND u.IsActive = 1
  AND u.IsDeleted = 0", connection, transaction))
                {
                    activeSuperAdmins = Convert.ToInt32(await countCommand.ExecuteScalarAsync());
                }

                using (var existsCommand = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.UserRoles ur WITH (UPDLOCK, HOLDLOCK)
    WHERE UserId = @UserId
      AND RoleId = @RoleId
) THEN 1 ELSE 0 END", connection, transaction))
                {
                    existsCommand.Parameters.AddWithValue("@UserId", userId);
                    existsCommand.Parameters.AddWithValue("@RoleId", roleId);
                    userHasSuperAdmin = Convert.ToInt32(await existsCommand.ExecuteScalarAsync()) == 1;
                }

                if (userHasSuperAdmin && activeSuperAdmins <= 1)
                {
                    await transaction.RollbackAsync();
                    return (false, "Cannot remove the last active Super Admin role.");
                }
            }

            using (var deleteCommand = new SqlCommand(@"
DELETE FROM dbo.UserRoles
WHERE UserId = @UserId
  AND RoleId = @RoleId", connection, transaction))
            {
                deleteCommand.Parameters.AddWithValue("@UserId", userId);
                deleteCommand.Parameters.AddWithValue("@RoleId", roleId);

                var affected = await deleteCommand.ExecuteNonQueryAsync();
                if (affected == 0)
                {
                    await transaction.RollbackAsync();
                    return (false, "Role assignment not found.");
                }
            }

            await transaction.CommitAsync();
            return (true, "Role removed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<(bool Success, string Message)> ReplaceAsync(int userId, List<int> roleIds, int? assignedBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable);

        try
        {
            var currentRoles = new List<(int RoleId, string NormalizedRoleName)>();

            using (var currentRolesCommand = new SqlCommand(@"
SELECT r.RoleId, r.NormalizedRoleName
FROM dbo.UserRoles ur WITH (UPDLOCK, HOLDLOCK)
INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
WHERE ur.UserId = @UserId", connection, transaction))
            {
                currentRolesCommand.Parameters.AddWithValue("@UserId", userId);

                using var reader = await currentRolesCommand.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    currentRoles.Add((
                        reader.GetInt32(reader.GetOrdinal("RoleId")),
                        reader.GetString(reader.GetOrdinal("NormalizedRoleName"))));
                }
            }

            var currentlySuperAdmin = currentRoles.Any(r => r.NormalizedRoleName == "SUPERADMIN");
            var currentSuperAdminRoleId = currentRoles
                .FirstOrDefault(r => r.NormalizedRoleName == "SUPERADMIN")
                .RoleId;

            if (currentlySuperAdmin && !roleIds.Contains(currentSuperAdminRoleId))
            {
                int activeSuperAdmins;

                using (var countCommand = new SqlCommand(@"
SELECT COUNT(DISTINCT ur.UserId)
FROM dbo.UserRoles ur WITH (UPDLOCK, HOLDLOCK)
INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
INNER JOIN dbo.AppUsers u ON u.UserId = ur.UserId
WHERE r.NormalizedRoleName = N'SUPERADMIN'
  AND r.IsActive = 1
  AND u.IsActive = 1
  AND u.IsDeleted = 0", connection, transaction))
                {
                    activeSuperAdmins = Convert.ToInt32(await countCommand.ExecuteScalarAsync());
                }

                if (activeSuperAdmins <= 1)
                {
                    await transaction.RollbackAsync();
                    return (false, "Cannot remove the last active Super Admin role.");
                }
            }

            using (var deleteCommand = new SqlCommand(@"
DELETE FROM dbo.UserRoles
WHERE UserId = @UserId", connection, transaction))
            {
                deleteCommand.Parameters.AddWithValue("@UserId", userId);
                await deleteCommand.ExecuteNonQueryAsync();
            }

            foreach (var roleId in roleIds.Distinct())
            {
                using var insertCommand = new SqlCommand(@"
INSERT INTO dbo.UserRoles
(
    UserId,
    RoleId,
    AssignedBy
)
VALUES
(
    @UserId,
    @RoleId,
    @AssignedBy
)", connection, transaction);

                insertCommand.Parameters.AddWithValue("@UserId", userId);
                insertCommand.Parameters.AddWithValue("@RoleId", roleId);
                insertCommand.Parameters.AddWithValue("@AssignedBy", (object?)assignedBy ?? DBNull.Value);

                await insertCommand.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            return (true, "User roles replaced successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}