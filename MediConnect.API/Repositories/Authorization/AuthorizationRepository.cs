using MediConnect.API.Data;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authorization;

public class AuthorizationRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public AuthorizationRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<bool> HasPermissionAsync(int userId, string permissionCode)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.AppUsers u
    INNER JOIN dbo.UserRoles ur ON ur.UserId = u.UserId
    INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
    INNER JOIN dbo.RolePermissions rp ON rp.RoleId = r.RoleId
    INNER JOIN dbo.Permissions p ON p.PermissionId = rp.PermissionId
    WHERE u.UserId = @UserId
      AND u.IsActive = 1
      AND u.IsDeleted = 0
      AND r.IsActive = 1
      AND p.IsActive = 1
      AND p.PermissionCode = @PermissionCode
      AND rp.IsAllowed = 1
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@PermissionCode", permissionCode);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }
}