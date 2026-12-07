using MediConnect.API.Data;
using MediConnect.API.Models.Authorization;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authorization;

public class MenuRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public MenuRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<Menu>> GetAllAsync(bool includeInactive = false)
    {
        var menus = new List<Menu>();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        var sql = @"
SELECT MenuId, ParentMenuId, MenuName, MenuCode, MenuUrl, Icon, SortOrder, IsVisible, IsActive
FROM dbo.Menus";

        if (!includeInactive)
        {
            sql += " WHERE IsActive = 1";
        }

        sql += " ORDER BY ISNULL(ParentMenuId, MenuId), SortOrder, MenuName";

        using var command = new SqlCommand(sql, connection);
        using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            menus.Add(MapMenu(reader));
        }

        return menus;
    }

    public async Task<Menu?> GetByIdAsync(int menuId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT MenuId, ParentMenuId, MenuName, MenuCode, MenuUrl, Icon, SortOrder, IsVisible, IsActive
FROM dbo.Menus
WHERE MenuId = @MenuId", connection);

        command.Parameters.AddWithValue("@MenuId", menuId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return MapMenu(reader);
    }

    public async Task<Menu?> GetByCodeAsync(string menuCode)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT MenuId, ParentMenuId, MenuName, MenuCode, MenuUrl, Icon, SortOrder, IsVisible, IsActive
FROM dbo.Menus
WHERE MenuCode = @MenuCode", connection);

        command.Parameters.AddWithValue("@MenuCode", menuCode);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return MapMenu(reader);
    }

    public async Task<int> CreateAsync(Menu menu)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.Menus
(
    ParentMenuId,
    MenuName,
    MenuCode,
    MenuUrl,
    Icon,
    SortOrder,
    IsVisible,
    IsActive
)
OUTPUT INSERTED.MenuId
VALUES
(
    @ParentMenuId,
    @MenuName,
    @MenuCode,
    @MenuUrl,
    @Icon,
    @SortOrder,
    @IsVisible,
    @IsActive
)", connection);

        command.Parameters.AddWithValue("@ParentMenuId", (object?)menu.ParentMenuId ?? DBNull.Value);
        command.Parameters.AddWithValue("@MenuName", menu.MenuName);
        command.Parameters.AddWithValue("@MenuCode", menu.MenuCode);
        command.Parameters.AddWithValue("@MenuUrl", (object?)menu.MenuUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@Icon", (object?)menu.Icon ?? DBNull.Value);
        command.Parameters.AddWithValue("@SortOrder", menu.SortOrder);
        command.Parameters.AddWithValue("@IsVisible", menu.IsVisible);
        command.Parameters.AddWithValue("@IsActive", menu.IsActive);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<bool> UpdateAsync(Menu menu)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.Menus
SET ParentMenuId = @ParentMenuId,
    MenuName = @MenuName,
    MenuCode = @MenuCode,
    MenuUrl = @MenuUrl,
    Icon = @Icon,
    SortOrder = @SortOrder,
    IsVisible = @IsVisible,
    IsActive = @IsActive
WHERE MenuId = @MenuId", connection);

        command.Parameters.AddWithValue("@ParentMenuId", (object?)menu.ParentMenuId ?? DBNull.Value);
        command.Parameters.AddWithValue("@MenuName", menu.MenuName);
        command.Parameters.AddWithValue("@MenuCode", menu.MenuCode);
        command.Parameters.AddWithValue("@MenuUrl", (object?)menu.MenuUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@Icon", (object?)menu.Icon ?? DBNull.Value);
        command.Parameters.AddWithValue("@SortOrder", menu.SortOrder);
        command.Parameters.AddWithValue("@IsVisible", menu.IsVisible);
        command.Parameters.AddWithValue("@IsActive", menu.IsActive);
        command.Parameters.AddWithValue("@MenuId", menu.MenuId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> SetStatusAsync(int menuId, bool isActive)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
UPDATE dbo.Menus
SET IsActive = @IsActive
WHERE MenuId = @MenuId", connection);

        command.Parameters.AddWithValue("@IsActive", isActive);
        command.Parameters.AddWithValue("@MenuId", menuId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(int menuId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
DELETE FROM dbo.Menus
WHERE MenuId = @MenuId", connection);

        command.Parameters.AddWithValue("@MenuId", menuId);

        var affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<int> CountChildrenAsync(int menuId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT COUNT(*)
FROM dbo.Menus
WHERE ParentMenuId = @MenuId", connection);

        command.Parameters.AddWithValue("@MenuId", menuId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<int> CountRoleAssignmentsAsync(int menuId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT COUNT(*)
FROM dbo.RoleMenuPermissions
WHERE MenuId = @MenuId", connection);

        command.Parameters.AddWithValue("@MenuId", menuId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<bool> HasChildrenAsync(int menuId)
    {
        return await CountChildrenAsync(menuId) > 0;
    }

    public async Task<bool> HasRoleAssignmentsAsync(int menuId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.RoleMenuPermissions
    WHERE MenuId = @MenuId
) THEN 1 ELSE 0 END", connection);

        command.Parameters.AddWithValue("@MenuId", menuId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    public async Task<bool> IsDescendantAsync(int menuId, int candidateParentId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
WITH MenuHierarchy AS
(
    SELECT MenuId, ParentMenuId
    FROM dbo.Menus
    WHERE MenuId = @CandidateParentId

    UNION ALL

    SELECT m.MenuId, m.ParentMenuId
    FROM dbo.Menus m
    INNER JOIN MenuHierarchy h ON h.ParentMenuId = m.MenuId
)
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM MenuHierarchy
    WHERE MenuId = @MenuId
) THEN 1 ELSE 0 END
OPTION (MAXRECURSION 0)", connection);

        command.Parameters.AddWithValue("@MenuId", menuId);
        command.Parameters.AddWithValue("@CandidateParentId", candidateParentId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }

    private static Menu MapMenu(SqlDataReader reader)
    {
        return new Menu
        {
            MenuId = reader.GetInt32(reader.GetOrdinal("MenuId")),
            ParentMenuId = reader.IsDBNull(reader.GetOrdinal("ParentMenuId")) ? null : reader.GetInt32(reader.GetOrdinal("ParentMenuId")),
            MenuName = reader.GetString(reader.GetOrdinal("MenuName")),
            MenuCode = reader.GetString(reader.GetOrdinal("MenuCode")),
            MenuUrl = reader.IsDBNull(reader.GetOrdinal("MenuUrl")) ? null : reader.GetString(reader.GetOrdinal("MenuUrl")),
            Icon = reader.IsDBNull(reader.GetOrdinal("Icon")) ? null : reader.GetString(reader.GetOrdinal("Icon")),
            SortOrder = reader.GetInt32(reader.GetOrdinal("SortOrder")),
            IsVisible = reader.GetBoolean(reader.GetOrdinal("IsVisible")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
        };
    }
}