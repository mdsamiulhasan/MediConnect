using System.Data;
using MediConnect.API.Data;
using MediConnect.API.Models.Content;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Content;

public sealed class ContentAccessRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public ContentAccessRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<bool> HasUserGrantAsync(long contentId, int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.ContentAccessUsers cau
    INNER JOIN dbo.AppUsers u ON u.UserId = cau.UserId
    WHERE cau.ContentId = @ContentId AND cau.UserId = @UserId
      AND cau.CanView = 1 AND u.IsActive = 1 AND u.IsDeleted = 0
) THEN 1 ELSE 0 END", connection);
        command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task<bool> HasActiveRoleGrantAsync(long contentId, int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.ContentAccessRoles car
    INNER JOIN dbo.Roles r ON r.RoleId = car.RoleId AND r.IsActive = 1
    INNER JOIN dbo.UserRoles ur ON ur.RoleId = r.RoleId AND ur.UserId = @UserId
    INNER JOIN dbo.AppUsers u ON u.UserId = ur.UserId AND u.IsActive = 1 AND u.IsDeleted = 0
    WHERE car.ContentId = @ContentId AND car.CanView = 1
) THEN 1 ELSE 0 END", connection);
        command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task<List<ContentAccessUser>> GetAssignedUsersAsync(long contentId)
    {
        var users = new List<ContentAccessUser>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT u.UserId, u.FullName, u.Email, u.IsActive, cau.CanView, cau.CanDownload
FROM dbo.ContentAccessUsers cau
INNER JOIN dbo.AppUsers u ON u.UserId = cau.UserId
WHERE cau.ContentId = @ContentId
ORDER BY u.FullName, u.UserId", connection);
        command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            users.Add(new ContentAccessUser
            {
                UserId = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Email = reader.GetString(2),
                IsActive = reader.GetBoolean(3),
                CanView = reader.GetBoolean(4),
                CanDownload = reader.GetBoolean(5)
            });
        }
        return users;
    }

    public async Task<List<ContentAccessRole>> GetAssignedRolesAsync(long contentId)
    {
        var roles = new List<ContentAccessRole>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT r.RoleId, r.RoleName, r.IsActive, car.CanView, car.CanDownload
FROM dbo.ContentAccessRoles car
INNER JOIN dbo.Roles r ON r.RoleId = car.RoleId
WHERE car.ContentId = @ContentId
ORDER BY r.RoleName, r.RoleId", connection);
        command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            roles.Add(new ContentAccessRole
            {
                RoleId = reader.GetInt32(0),
                RoleName = reader.GetString(1),
                IsActive = reader.GetBoolean(2),
                CanView = reader.GetBoolean(3),
                CanDownload = reader.GetBoolean(4)
            });
        }
        return roles;
    }

    public async Task<List<ContentAccessUserOption>> SearchActiveUsersAsync(string? search)
    {
        var users = new List<ContentAccessUserOption>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT TOP (50) UserId, FullName, Email
FROM dbo.AppUsers
WHERE IsActive = 1 AND IsDeleted = 0
  AND (@Search IS NULL OR FullName LIKE @Search ESCAPE '\' OR Email LIKE @Search ESCAPE '\')
ORDER BY FullName, UserId", connection);
        var searchParam = command.Parameters.Add("@Search", SqlDbType.NVarChar, 520);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (normalizedSearch?.Length > 250) normalizedSearch = normalizedSearch[..250];
        searchParam.Value = string.IsNullOrWhiteSpace(normalizedSearch)
            ? DBNull.Value
            : "%" + EscapeLike(normalizedSearch) + "%";
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            users.Add(new ContentAccessUserOption
            {
                UserId = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Email = reader.GetString(2)
            });
        }
        return users;
    }

    public async Task<List<ContentAccessRoleOption>> GetActiveRolesAsync()
    {
        var roles = new List<ContentAccessRoleOption>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT RoleId, RoleName
FROM dbo.Roles
WHERE IsActive = 1
ORDER BY RoleName, RoleId", connection);
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            roles.Add(new ContentAccessRoleOption
            {
                RoleId = reader.GetInt32(0),
                RoleName = reader.GetString(1)
            });
        }
        return roles;
    }

    public async Task<bool> IsActiveUserAsync(int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1 FROM dbo.AppUsers WHERE UserId = @UserId AND IsActive = 1 AND IsDeleted = 0
) THEN 1 ELSE 0 END", connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task<bool> IsActiveRoleAsync(int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1 FROM dbo.Roles WHERE RoleId = @RoleId AND IsActive = 1
) THEN 1 ELSE 0 END", connection);
        command.Parameters.Add("@RoleId", SqlDbType.Int).Value = roleId;
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task AddUserAssignmentsAsync(long contentId, IReadOnlyCollection<int> userIds, int grantedBy)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            foreach (var userId in userIds)
            {
                using var command = new SqlCommand(@"
INSERT INTO dbo.ContentAccessUsers (ContentId, UserId, CanView, CanDownload, GrantedBy)
VALUES (@ContentId, @UserId, 1, 0, @GrantedBy)", connection, transaction);
                command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
                command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                command.Parameters.Add("@GrantedBy", SqlDbType.Int).Value = grantedBy;
                await command.ExecuteNonQueryAsync();
            }
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task AddRoleAssignmentsAsync(long contentId, IReadOnlyCollection<int> roleIds)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            foreach (var roleId in roleIds)
            {
                using var command = new SqlCommand(@"
INSERT INTO dbo.ContentAccessRoles (ContentId, RoleId, CanView, CanDownload)
VALUES (@ContentId, @RoleId, 1, 0)", connection, transaction);
                command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
                command.Parameters.Add("@RoleId", SqlDbType.Int).Value = roleId;
                await command.ExecuteNonQueryAsync();
            }
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> RemoveUserAssignmentAsync(long contentId, int userId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
DELETE FROM dbo.ContentAccessUsers WHERE ContentId = @ContentId AND UserId = @UserId", connection);
        command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> RemoveRoleAssignmentAsync(long contentId, int roleId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
DELETE FROM dbo.ContentAccessRoles WHERE ContentId = @ContentId AND RoleId = @RoleId", connection);
        command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
        command.Parameters.Add("@RoleId", SqlDbType.Int).Value = roleId;
        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateVisibilityAsync(long contentId, string visibility, int modifiedBy, byte[] rowVersion)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
UPDATE dbo.Contents
SET Visibility = @Visibility, ModifiedBy = @ModifiedBy, ModifiedAt = SYSUTCDATETIME()
WHERE ContentId = @ContentId AND IsDeleted = 0 AND RowVersion = @RowVersion", connection);
        command.Parameters.Add("@Visibility", SqlDbType.NVarChar, 30).Value = visibility;
        command.Parameters.Add("@ModifiedBy", SqlDbType.Int).Value = modifiedBy;
        command.Parameters.Add("@ContentId", SqlDbType.BigInt).Value = contentId;
        command.Parameters.Add("@RowVersion", SqlDbType.VarBinary, 8).Value = rowVersion;
        return await command.ExecuteNonQueryAsync() > 0;
    }

    private static string EscapeLike(string value) => value
        .Replace("\\", "\\\\")
        .Replace("%", "\\%")
        .Replace("_", "\\_")
        .Replace("[", "\\[");
}
