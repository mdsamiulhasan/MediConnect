using System.Data;
using MediConnect.API.Data;
using MediConnect.API.Models.NoticeBoard;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.NoticeBoard;

public class NoticeBoardRepository
{
    private readonly DbConnectionFactory _factory;

    public NoticeBoardRepository(DbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<List<NoticeBoardItem>> GetAllAsync(
        string? search = null,
        string? category = null,
        byte? priority = null,
        string? status = null)
    {
        var list = new List<NoticeBoardItem>();
        var normalizedStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToLowerInvariant();

        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT NoticeBoardId, Title, Content, Category, Priority, IsPinned, IsPublished,
       PublishFromUtc, PublishToUtc, IsDeleted, CreatedBy, CreatedAtUtc, UpdatedBy, UpdatedAtUtc
FROM dbo.NoticeBoards
WHERE IsDeleted = 0
  AND (@Search IS NULL OR Title LIKE @Search OR Content LIKE @Search OR ISNULL(Category, N'') LIKE @Search)
  AND (@Category IS NULL OR Category = @Category)
  AND (@Priority IS NULL OR Priority = @Priority)
  AND (
        @Status IS NULL
        OR (@Status = N'draft'     AND IsPublished = 0)
        OR (@Status = N'scheduled' AND IsPublished = 1 AND PublishFromUtc IS NOT NULL AND PublishFromUtc > @NowUtc)
        OR (@Status = N'expired'   AND IsPublished = 1 AND PublishToUtc IS NOT NULL AND PublishToUtc < @NowUtc)
        OR (@Status = N'active'    AND IsPublished = 1
                                   AND (PublishFromUtc IS NULL OR PublishFromUtc <= @NowUtc)
                                   AND (PublishToUtc IS NULL OR PublishToUtc >= @NowUtc))
      )
ORDER BY IsPinned DESC, Priority DESC, COALESCE(PublishFromUtc, CreatedAtUtc) DESC, NoticeBoardId DESC", conn);

        cmd.Parameters.Add("@Search", SqlDbType.NVarChar, 210).Value =
            string.IsNullOrWhiteSpace(search) ? DBNull.Value : $"%{search.Trim()}%";
        cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 50).Value =
            string.IsNullOrWhiteSpace(category) ? DBNull.Value : category.Trim();
        cmd.Parameters.Add("@Priority", SqlDbType.TinyInt).Value =
            priority.HasValue ? priority.Value : DBNull.Value;
        cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value =
            normalizedStatus == null ? DBNull.Value : normalizedStatus;
        cmd.Parameters.Add("@NowUtc", SqlDbType.DateTime2).Value = DateTime.UtcNow;

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    public async Task<NoticeBoardItem?> GetByIdAsync(int id)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT NoticeBoardId, Title, Content, Category, Priority, IsPinned, IsPublished,
       PublishFromUtc, PublishToUtc, IsDeleted, CreatedBy, CreatedAtUtc, UpdatedBy, UpdatedAtUtc
FROM dbo.NoticeBoards
WHERE NoticeBoardId = @Id AND IsDeleted = 0", conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<int> CreateAsync(NoticeBoardItem item)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
INSERT INTO dbo.NoticeBoards
    (Title, Content, Category, Priority, IsPinned, IsPublished, PublishFromUtc, PublishToUtc, IsDeleted, CreatedBy, CreatedAtUtc)
OUTPUT INSERTED.NoticeBoardId
VALUES
    (@Title, @Content, @Category, @Priority, @IsPinned, @IsPublished, @PublishFromUtc, @PublishToUtc, 0, @CreatedBy, SYSUTCDATETIME())", conn);

        cmd.Parameters.Add("@Title", SqlDbType.NVarChar, 200).Value = item.Title.Trim();
        cmd.Parameters.Add("@Content", SqlDbType.NVarChar, -1).Value = item.Content.Trim();
        cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 50).Value =
            string.IsNullOrWhiteSpace(item.Category) ? DBNull.Value : item.Category.Trim();
        cmd.Parameters.Add("@Priority", SqlDbType.TinyInt).Value = item.Priority;
        cmd.Parameters.Add("@IsPinned", SqlDbType.Bit).Value = item.IsPinned;
        cmd.Parameters.Add("@IsPublished", SqlDbType.Bit).Value = item.IsPublished;
        cmd.Parameters.Add("@PublishFromUtc", SqlDbType.DateTime2).Value =
            item.PublishFromUtc.HasValue ? item.PublishFromUtc.Value : DBNull.Value;
        cmd.Parameters.Add("@PublishToUtc", SqlDbType.DateTime2).Value =
            item.PublishToUtc.HasValue ? item.PublishToUtc.Value : DBNull.Value;
        cmd.Parameters.Add("@CreatedBy", SqlDbType.NVarChar, 100).Value = item.CreatedBy;

        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task<bool> UpdateAsync(NoticeBoardItem item)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
UPDATE dbo.NoticeBoards
SET Title = @Title,
    Content = @Content,
    Category = @Category,
    Priority = @Priority,
    IsPinned = @IsPinned,
    IsPublished = @IsPublished,
    PublishFromUtc = @PublishFromUtc,
    PublishToUtc = @PublishToUtc,
    UpdatedBy = @UpdatedBy,
    UpdatedAtUtc = SYSUTCDATETIME()
WHERE NoticeBoardId = @NoticeBoardId AND IsDeleted = 0", conn);

        cmd.Parameters.Add("@NoticeBoardId", SqlDbType.Int).Value = item.NoticeBoardId;
        cmd.Parameters.Add("@Title", SqlDbType.NVarChar, 200).Value = item.Title.Trim();
        cmd.Parameters.Add("@Content", SqlDbType.NVarChar, -1).Value = item.Content.Trim();
        cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 50).Value =
            string.IsNullOrWhiteSpace(item.Category) ? DBNull.Value : item.Category.Trim();
        cmd.Parameters.Add("@Priority", SqlDbType.TinyInt).Value = item.Priority;
        cmd.Parameters.Add("@IsPinned", SqlDbType.Bit).Value = item.IsPinned;
        cmd.Parameters.Add("@IsPublished", SqlDbType.Bit).Value = item.IsPublished;
        cmd.Parameters.Add("@PublishFromUtc", SqlDbType.DateTime2).Value =
            item.PublishFromUtc.HasValue ? item.PublishFromUtc.Value : DBNull.Value;
        cmd.Parameters.Add("@PublishToUtc", SqlDbType.DateTime2).Value =
            item.PublishToUtc.HasValue ? item.PublishToUtc.Value : DBNull.Value;
        cmd.Parameters.Add("@UpdatedBy", SqlDbType.NVarChar, 100).Value = (object?)item.UpdatedBy ?? DBNull.Value;

        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> SetPublishedAsync(int id, bool isPublished, string updatedBy)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
UPDATE dbo.NoticeBoards
SET IsPublished = @IsPublished,
    UpdatedBy = @UpdatedBy,
    UpdatedAtUtc = SYSUTCDATETIME()
WHERE NoticeBoardId = @Id AND IsDeleted = 0", conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        cmd.Parameters.Add("@IsPublished", SqlDbType.Bit).Value = isPublished;
        cmd.Parameters.Add("@UpdatedBy", SqlDbType.NVarChar, 100).Value = updatedBy;
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> SetPinnedAsync(int id, bool isPinned, string updatedBy)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
UPDATE dbo.NoticeBoards
SET IsPinned = @IsPinned,
    UpdatedBy = @UpdatedBy,
    UpdatedAtUtc = SYSUTCDATETIME()
WHERE NoticeBoardId = @Id AND IsDeleted = 0", conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        cmd.Parameters.Add("@IsPinned", SqlDbType.Bit).Value = isPinned;
        cmd.Parameters.Add("@UpdatedBy", SqlDbType.NVarChar, 100).Value = updatedBy;
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(int id, string updatedBy)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
UPDATE dbo.NoticeBoards
SET IsDeleted = 1,
    UpdatedBy = @UpdatedBy,
    UpdatedAtUtc = SYSUTCDATETIME()
WHERE NoticeBoardId = @Id AND IsDeleted = 0", conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        cmd.Parameters.Add("@UpdatedBy", SqlDbType.NVarChar, 100).Value = updatedBy;
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static NoticeBoardItem Map(SqlDataReader reader) => new()
    {
        NoticeBoardId = reader.GetInt32(reader.GetOrdinal("NoticeBoardId")),
        Title = reader.GetString(reader.GetOrdinal("Title")),
        Content = reader.GetString(reader.GetOrdinal("Content")),
        Category = reader.IsDBNull(reader.GetOrdinal("Category")) ? null : reader.GetString(reader.GetOrdinal("Category")),
        Priority = reader.GetByte(reader.GetOrdinal("Priority")),
        IsPinned = reader.GetBoolean(reader.GetOrdinal("IsPinned")),
        IsPublished = reader.GetBoolean(reader.GetOrdinal("IsPublished")),
        PublishFromUtc = reader.IsDBNull(reader.GetOrdinal("PublishFromUtc")) ? null : DateTime.SpecifyKind(reader.GetDateTime(reader.GetOrdinal("PublishFromUtc")), DateTimeKind.Utc),
        PublishToUtc = reader.IsDBNull(reader.GetOrdinal("PublishToUtc")) ? null : DateTime.SpecifyKind(reader.GetDateTime(reader.GetOrdinal("PublishToUtc")), DateTimeKind.Utc),
        IsDeleted = reader.GetBoolean(reader.GetOrdinal("IsDeleted")),
        CreatedBy = reader.GetString(reader.GetOrdinal("CreatedBy")),
        CreatedAtUtc = DateTime.SpecifyKind(reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")), DateTimeKind.Utc),
        UpdatedBy = reader.IsDBNull(reader.GetOrdinal("UpdatedBy")) ? null : reader.GetString(reader.GetOrdinal("UpdatedBy")),
        UpdatedAtUtc = reader.IsDBNull(reader.GetOrdinal("UpdatedAtUtc")) ? null : DateTime.SpecifyKind(reader.GetDateTime(reader.GetOrdinal("UpdatedAtUtc")), DateTimeKind.Utc)
    };
}
