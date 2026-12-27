using MediConnect.API.Data;
using MediConnect.API.Models.Authorization;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authorization;

public class RoleMenuPermissionRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public RoleMenuPermissionRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<RoleMenuPermissionVM>> GetByRoleIdAsync(int roleId)
    {
        var permissions = new List<RoleMenuPermissionVM>();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT
    rmp.RoleMenuPermissionId,
    rmp.RoleId,
    m.MenuId,
    rmp.CanView,
    rmp.CanAdd,
    rmp.CanEdit,
    rmp.CanDelete,
    rmp.CanExport
FROM dbo.RoleMenuPermissions rmp
INNER JOIN dbo.Menus m ON m.MenuId = rmp.MenuId
WHERE rmp.RoleId = @RoleId
ORDER BY m.SortOrder, m.MenuName", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            permissions.Add(new RoleMenuPermissionVM
            {
                RoleMenuPermissionId = reader.GetInt32(reader.GetOrdinal("RoleMenuPermissionId")),
                RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
                MenuId = reader.GetInt32(reader.GetOrdinal("MenuId")),
                CanView = reader.GetBoolean(reader.GetOrdinal("CanView")),
                CanAdd = reader.GetBoolean(reader.GetOrdinal("CanAdd")),
                CanEdit = reader.GetBoolean(reader.GetOrdinal("CanEdit")),
                CanDelete = reader.GetBoolean(reader.GetOrdinal("CanDelete")),
                CanExport = reader.GetBoolean(reader.GetOrdinal("CanExport"))
            });
        }

        return permissions;
    }

    public async Task<bool> ExistsAsync(int roleId, int menuId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.RoleMenuPermissions
    WHERE RoleId = @RoleId
      AND MenuId = @MenuId
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@MenuId", menuId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task AssignAsync(int roleId, int menuId, bool canView, bool canAdd, bool canEdit, bool canDelete, bool canExport)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.RoleMenuPermissions
(
    RoleId,
    MenuId,
    CanView,
    CanAdd,
    CanEdit,
    CanDelete,
    CanExport
)
VALUES
(
    @RoleId,
    @MenuId,
    @CanView,
    @CanAdd,
    @CanEdit,
    @CanDelete,
    @CanExport
)", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@MenuId", menuId);
        command.Parameters.AddWithValue("@CanView", canView);
        command.Parameters.AddWithValue("@CanAdd", canAdd);
        command.Parameters.AddWithValue("@CanEdit", canEdit);
        command.Parameters.AddWithValue("@CanDelete", canDelete);
        command.Parameters.AddWithValue("@CanExport", canExport);

        await command.ExecuteNonQueryAsync();
    }

    public async Task<bool> UpdateAsync(int roleId, int menuId, bool canView, bool canAdd, bool canEdit, bool canDelete, bool canExport)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.RoleMenuPermissions
SET CanView = @CanView,
    CanAdd = @CanAdd,
    CanEdit = @CanEdit,
    CanDelete = @CanDelete,
    CanExport = @CanExport
WHERE RoleId = @RoleId
  AND MenuId = @MenuId", connection);

        command.Parameters.AddWithValue("@CanView", canView);
        command.Parameters.AddWithValue("@CanAdd", canAdd);
        command.Parameters.AddWithValue("@CanEdit", canEdit);
        command.Parameters.AddWithValue("@CanDelete", canDelete);
        command.Parameters.AddWithValue("@CanExport", canExport);
        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@MenuId", menuId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> RemoveAsync(int roleId, int menuId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
DELETE FROM dbo.RoleMenuPermissions
WHERE RoleId = @RoleId
  AND MenuId = @MenuId", connection);

        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@MenuId", menuId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task BulkAssignAsync(int roleId, List<int> menuIds, bool canView, bool canAdd, bool canEdit, bool canDelete, bool canExport)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        try
        {
            foreach (var menuId in menuIds.Distinct())
            {
                if (await ExistsAsync(roleId, menuId, transaction))
                {
                    using var updateCommand = new SqlCommand(@"
UPDATE dbo.RoleMenuPermissions
SET CanView = @CanView,
    CanAdd = @CanAdd,
    CanEdit = @CanEdit,
    CanDelete = @CanDelete,
    CanExport = @CanExport
WHERE RoleId = @RoleId
  AND MenuId = @MenuId", connection, transaction);

                    updateCommand.Parameters.AddWithValue("@CanView", canView);
                    updateCommand.Parameters.AddWithValue("@CanAdd", canAdd);
                    updateCommand.Parameters.AddWithValue("@CanEdit", canEdit);
                    updateCommand.Parameters.AddWithValue("@CanDelete", canDelete);
                    updateCommand.Parameters.AddWithValue("@CanExport", canExport);
                    updateCommand.Parameters.AddWithValue("@RoleId", roleId);
                    updateCommand.Parameters.AddWithValue("@MenuId", menuId);

                    await updateCommand.ExecuteNonQueryAsync();
                }
                else
                {
                    using var insertCommand = new SqlCommand(@"
INSERT INTO dbo.RoleMenuPermissions
(
    RoleId,
    MenuId,
    CanView,
    CanAdd,
    CanEdit,
    CanDelete,
    CanExport
)
VALUES
(
    @RoleId,
    @MenuId,
    @CanView,
    @CanAdd,
    @CanEdit,
    @CanDelete,
    @CanExport
)", connection, transaction);

                    insertCommand.Parameters.AddWithValue("@RoleId", roleId);
                    insertCommand.Parameters.AddWithValue("@MenuId", menuId);
                    insertCommand.Parameters.AddWithValue("@CanView", canView);
                    insertCommand.Parameters.AddWithValue("@CanAdd", canAdd);
                    insertCommand.Parameters.AddWithValue("@CanEdit", canEdit);
                    insertCommand.Parameters.AddWithValue("@CanDelete", canDelete);
                    insertCommand.Parameters.AddWithValue("@CanExport", canExport);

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

    public async Task<bool> IsUserActiveAsync(int userId)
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

    /// <summary>
    /// Returns the menus the user may view. When a user has multiple active roles,
    /// the most permissive action flag wins for every menu (logical OR).
    /// </summary>
    public async Task<List<UserMenuVM>> GetUserMenusAsync(int userId)
    {
        var menus = new List<UserMenuVM>();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT
    m.MenuId,
    m.ParentMenuId,
    m.MenuName,
    m.MenuCode,
    m.MenuUrl,
    m.Icon,
    m.SortOrder,
    CAST(MAX(CASE WHEN rmp.CanView = 1 THEN 1 ELSE 0 END) AS BIT) AS CanView,
    CAST(MAX(CASE WHEN rmp.CanAdd = 1 THEN 1 ELSE 0 END) AS BIT) AS CanAdd,
    CAST(MAX(CASE WHEN rmp.CanEdit = 1 THEN 1 ELSE 0 END) AS BIT) AS CanEdit,
    CAST(MAX(CASE WHEN rmp.CanDelete = 1 THEN 1 ELSE 0 END) AS BIT) AS CanDelete,
    CAST(MAX(CASE WHEN rmp.CanExport = 1 THEN 1 ELSE 0 END) AS BIT) AS CanExport
FROM dbo.AppUsers u
INNER JOIN dbo.UserRoles ur ON ur.UserId = u.UserId
INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
INNER JOIN dbo.RoleMenuPermissions rmp ON rmp.RoleId = r.RoleId
INNER JOIN dbo.Menus m ON m.MenuId = rmp.MenuId
WHERE u.UserId = @UserId
  AND u.IsActive = 1
  AND u.IsDeleted = 0
  AND r.IsActive = 1
  AND m.IsActive = 1
  AND m.IsVisible = 1
  AND rmp.CanView = 1
GROUP BY
    m.MenuId,
    m.ParentMenuId,
    m.MenuName,
    m.MenuCode,
    m.MenuUrl,
    m.Icon,
    m.SortOrder
ORDER BY ISNULL(m.ParentMenuId, m.MenuId), m.SortOrder, m.MenuName", connection);

        command.Parameters.AddWithValue("@UserId", userId);

        using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                menus.Add(new UserMenuVM
                {
                    MenuId = reader.GetInt32(reader.GetOrdinal("MenuId")),
                    ParentMenuId = reader.IsDBNull(reader.GetOrdinal("ParentMenuId")) ? null : reader.GetInt32(reader.GetOrdinal("ParentMenuId")),
                    MenuName = reader.GetString(reader.GetOrdinal("MenuName")),
                    MenuCode = reader.GetString(reader.GetOrdinal("MenuCode")),
                    MenuUrl = reader.IsDBNull(reader.GetOrdinal("MenuUrl")) ? null : reader.GetString(reader.GetOrdinal("MenuUrl")),
                    Icon = reader.IsDBNull(reader.GetOrdinal("Icon")) ? null : reader.GetString(reader.GetOrdinal("Icon")),
                    SortOrder = reader.GetInt32(reader.GetOrdinal("SortOrder")),
                    CanView = reader.GetBoolean(reader.GetOrdinal("CanView")),
                    CanAdd = reader.GetBoolean(reader.GetOrdinal("CanAdd")),
                    CanEdit = reader.GetBoolean(reader.GetOrdinal("CanEdit")),
                    CanDelete = reader.GetBoolean(reader.GetOrdinal("CanDelete")),
                    CanExport = reader.GetBoolean(reader.GetOrdinal("CanExport"))
                });
            }
        }

        using (var individualCommand = new SqlCommand(@"
SELECT m.MenuId,m.ParentMenuId,m.MenuName,m.MenuCode,m.MenuUrl,m.Icon,m.SortOrder,
       p.CanView,p.CanAdd,p.CanEdit,p.CanDelete,p.CanExport
FROM dbo.UserMenuPermissions p
JOIN dbo.Menus m ON m.MenuId=p.MenuId
JOIN dbo.AppUsers u ON u.UserId=p.UserId
WHERE p.UserId=@UserId AND u.IsActive=1 AND u.IsDeleted=0
  AND m.IsActive=1 AND m.IsVisible=1 AND p.CanView=1", connection))
        {
            individualCommand.Parameters.AddWithValue("@UserId", userId);
            using var individualReader = await individualCommand.ExecuteReaderAsync();
            while (await individualReader.ReadAsync())
            {
                var menuId = individualReader.GetInt32(individualReader.GetOrdinal("MenuId"));
                var existing = menus.FirstOrDefault(m => m.MenuId == menuId);
                if (existing != null)
                {
                    existing.CanView |= individualReader.GetBoolean(individualReader.GetOrdinal("CanView"));
                    existing.CanAdd |= individualReader.GetBoolean(individualReader.GetOrdinal("CanAdd"));
                    existing.CanEdit |= individualReader.GetBoolean(individualReader.GetOrdinal("CanEdit"));
                    existing.CanDelete |= individualReader.GetBoolean(individualReader.GetOrdinal("CanDelete"));
                    existing.CanExport |= individualReader.GetBoolean(individualReader.GetOrdinal("CanExport"));
                }
                else menus.Add(new UserMenuVM { MenuId=menuId, ParentMenuId=individualReader.IsDBNull(individualReader.GetOrdinal("ParentMenuId")) ? null : individualReader.GetInt32(individualReader.GetOrdinal("ParentMenuId")), MenuName=individualReader.GetString(individualReader.GetOrdinal("MenuName")), MenuCode=individualReader.GetString(individualReader.GetOrdinal("MenuCode")), MenuUrl=individualReader.IsDBNull(individualReader.GetOrdinal("MenuUrl")) ? null : individualReader.GetString(individualReader.GetOrdinal("MenuUrl")), Icon=individualReader.IsDBNull(individualReader.GetOrdinal("Icon")) ? null : individualReader.GetString(individualReader.GetOrdinal("Icon")), SortOrder=individualReader.GetInt32(individualReader.GetOrdinal("SortOrder")), CanView=individualReader.GetBoolean(individualReader.GetOrdinal("CanView")), CanAdd=individualReader.GetBoolean(individualReader.GetOrdinal("CanAdd")), CanEdit=individualReader.GetBoolean(individualReader.GetOrdinal("CanEdit")), CanDelete=individualReader.GetBoolean(individualReader.GetOrdinal("CanDelete")), CanExport=individualReader.GetBoolean(individualReader.GetOrdinal("CanExport")) });
            }
        }

        return menus;
    }

    /// <summary>
    /// Returns the effective action permissions for one menu, aggregated over all
    /// of the user's active roles. Returns null when the user has no active grant.
    /// </summary>
    public async Task<MenuPermissionSummaryVM?> GetEffectivePermissionsAsync(int userId, int menuId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT
    m.MenuId,
    m.MenuCode,
    CAST(MAX(CASE WHEN rmp.CanView = 1 THEN 1 ELSE 0 END) AS BIT) AS CanView,
    CAST(MAX(CASE WHEN rmp.CanAdd = 1 THEN 1 ELSE 0 END) AS BIT) AS CanAdd,
    CAST(MAX(CASE WHEN rmp.CanEdit = 1 THEN 1 ELSE 0 END) AS BIT) AS CanEdit,
    CAST(MAX(CASE WHEN rmp.CanDelete = 1 THEN 1 ELSE 0 END) AS BIT) AS CanDelete,
    CAST(MAX(CASE WHEN rmp.CanExport = 1 THEN 1 ELSE 0 END) AS BIT) AS CanExport
FROM dbo.AppUsers u
INNER JOIN dbo.UserRoles ur ON ur.UserId = u.UserId
INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
INNER JOIN dbo.RoleMenuPermissions rmp ON rmp.RoleId = r.RoleId
INNER JOIN dbo.Menus m ON m.MenuId = rmp.MenuId
WHERE u.UserId = @UserId
  AND u.IsActive = 1
  AND u.IsDeleted = 0
  AND r.IsActive = 1
  AND m.MenuId = @MenuId
  AND m.IsActive = 1
GROUP BY m.MenuId, m.MenuCode", connection);

        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@MenuId", menuId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new MenuPermissionSummaryVM
        {
            MenuId = reader.GetInt32(reader.GetOrdinal("MenuId")),
            MenuCode = reader.GetString(reader.GetOrdinal("MenuCode")),
            CanView = reader.GetBoolean(reader.GetOrdinal("CanView")),
            CanAdd = reader.GetBoolean(reader.GetOrdinal("CanAdd")),
            CanEdit = reader.GetBoolean(reader.GetOrdinal("CanEdit")),
            CanDelete = reader.GetBoolean(reader.GetOrdinal("CanDelete")),
            CanExport = reader.GetBoolean(reader.GetOrdinal("CanExport"))
        };
    }

    public async Task<bool> HasMenuPermissionAsync(int userId, int menuId, string permission)
    {
        if (userId <= 0 || menuId <= 0 || string.IsNullOrWhiteSpace(permission))
        {
            return false;
        }

        var columnName = permission.Trim().ToUpperInvariant() switch
        {
            "VIEW" => "CanView",
            "ADD" => "CanAdd",
            "EDIT" => "CanEdit",
            "DELETE" => "CanDelete",
            "EXPORT" => "CanExport",
            _ => null
        };

        if (columnName == null)
        {
            return false;
        }

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand($@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.AppUsers u
    INNER JOIN dbo.UserRoles ur ON ur.UserId = u.UserId
    INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId
    INNER JOIN dbo.RoleMenuPermissions rmp ON rmp.RoleId = r.RoleId
    INNER JOIN dbo.Menus m ON m.MenuId = rmp.MenuId
    WHERE u.UserId = @UserId
      AND u.IsActive = 1
      AND u.IsDeleted = 0
      AND r.IsActive = 1
      AND m.MenuId = @MenuId
      AND m.IsActive = 1
      AND rmp.{columnName} = 1
)
OR EXISTS
(
    SELECT 1 FROM dbo.UserMenuPermissions ump
    JOIN dbo.AppUsers u ON u.UserId=ump.UserId
    JOIN dbo.Menus m ON m.MenuId=ump.MenuId
    WHERE ump.UserId=@UserId AND u.IsActive=1 AND u.IsDeleted=0 AND m.IsActive=1
      AND ump.{columnName} = 1
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@MenuId", menuId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    private async Task<bool> ExistsAsync(int roleId, int menuId, SqlTransaction transaction)
    {
        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.RoleMenuPermissions
    WHERE RoleId = @RoleId
      AND MenuId = @MenuId
) THEN 1 ELSE 0 END", transaction.Connection!, transaction);

        command.Parameters.AddWithValue("@RoleId", roleId);
        command.Parameters.AddWithValue("@MenuId", menuId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }
}
