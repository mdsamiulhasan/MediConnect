using MediConnect.API.Data;
using MediConnect.API.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly DbConnectionFactory _connectionFactory;

    public UsersController(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    [HttpGet]
    [RequirePermission("USERS.VIEW")]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = true)
    {
        var users = new List<object>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        var sql = @"
SELECT u.UserId, u.FullName, u.UserName, u.Email, u.Phone, u.IsActive, u.IsDeleted, u.LastLoginAt, u.CreatedAt,
       STUFF((
            SELECT ', ' + r.RoleName
            FROM dbo.UserRoles ur
            JOIN dbo.Roles r ON r.RoleId = ur.RoleId
            WHERE ur.UserId = u.UserId
            ORDER BY r.RoleName
            FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS Roles
FROM dbo.AppUsers u
WHERE (@IncludeInactive = 1 OR (u.IsActive = 1 AND u.IsDeleted = 0))
ORDER BY u.CreatedAt DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@IncludeInactive", includeInactive ? 1 : 0);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            users.Add(new
            {
                userId = reader.GetInt32(reader.GetOrdinal("UserId")),
                fullName = reader.GetString(reader.GetOrdinal("FullName")),
                userName = reader.GetString(reader.GetOrdinal("UserName")),
                email = reader.GetString(reader.GetOrdinal("Email")),
                phone = reader.IsDBNull(reader.GetOrdinal("Phone")) ? null : reader.GetString(reader.GetOrdinal("Phone")),
                isActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                isDeleted = reader.GetBoolean(reader.GetOrdinal("IsDeleted")),
                lastLoginAt = reader.IsDBNull(reader.GetOrdinal("LastLoginAt")) ? (DateTime?)null : reader.GetDateTime(reader.GetOrdinal("LastLoginAt")),
                createdAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
                roles = reader.IsDBNull(reader.GetOrdinal("Roles")) ? "" : reader.GetString(reader.GetOrdinal("Roles"))
            });
        }

        return Ok(users);
    }
}
