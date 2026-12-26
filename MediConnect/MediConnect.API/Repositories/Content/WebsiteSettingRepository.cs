using MediConnect.API.Data;
using Microsoft.Data.SqlClient;
using WebsiteSettingModel = MediConnect.API.Models.Content.WebsiteSetting;

namespace MediConnect.API.Repositories.Content;

public class WebsiteSettingRepository
{
    private readonly DbConnectionFactory _factory;
    public WebsiteSettingRepository(DbConnectionFactory factory) { _factory = factory; }

    public async Task<List<WebsiteSettingModel>> GetAllAsync()
    {
        var list = new List<WebsiteSettingModel>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"SELECT SettingId, SettingKey, SettingValue, Description, ModifiedAt, ModifiedBy FROM dbo.WebsiteSettings ORDER BY SettingKey", conn);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<WebsiteSettingModel?> GetByIdAsync(int id)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"SELECT SettingId, SettingKey, SettingValue, Description, ModifiedAt, ModifiedBy FROM dbo.WebsiteSettings WHERE SettingId=@Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<int> CreateAsync(WebsiteSettingModel m, int? userId)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
INSERT INTO dbo.WebsiteSettings (SettingKey, SettingValue, Description, ModifiedAt, ModifiedBy)
OUTPUT INSERTED.SettingId
VALUES (@SettingKey, @SettingValue, @Description, SYSUTCDATETIME(), @ModifiedBy)", conn);
        cmd.Parameters.AddWithValue("@SettingKey", m.SettingKey.Trim());
        cmd.Parameters.AddWithValue("@SettingValue", (object?)m.SettingValue ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Description", (object?)m.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ModifiedBy", (object?)userId ?? DBNull.Value);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task<bool> UpdateAsync(WebsiteSettingModel m, int? userId)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
UPDATE dbo.WebsiteSettings
SET SettingKey=@SettingKey, SettingValue=@SettingValue, Description=@Description, ModifiedAt=SYSUTCDATETIME(), ModifiedBy=@ModifiedBy
WHERE SettingId=@SettingId", conn);
        cmd.Parameters.AddWithValue("@SettingId", m.SettingId);
        cmd.Parameters.AddWithValue("@SettingKey", m.SettingKey.Trim());
        cmd.Parameters.AddWithValue("@SettingValue", (object?)m.SettingValue ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Description", (object?)m.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ModifiedBy", (object?)userId ?? DBNull.Value);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand("DELETE FROM dbo.WebsiteSettings WHERE SettingId=@Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static WebsiteSettingModel Map(SqlDataReader r) => new()
    {
        SettingId = r.GetInt32(r.GetOrdinal("SettingId")),
        SettingKey = r.GetString(r.GetOrdinal("SettingKey")),
        SettingValue = r.IsDBNull(r.GetOrdinal("SettingValue")) ? null : r.GetString(r.GetOrdinal("SettingValue")),
        Description = r.IsDBNull(r.GetOrdinal("Description")) ? null : r.GetString(r.GetOrdinal("Description")),
        ModifiedAt = r.IsDBNull(r.GetOrdinal("ModifiedAt")) ? null : r.GetDateTime(r.GetOrdinal("ModifiedAt")),
        ModifiedBy = r.IsDBNull(r.GetOrdinal("ModifiedBy")) ? null : r.GetInt32(r.GetOrdinal("ModifiedBy"))
    };
}
