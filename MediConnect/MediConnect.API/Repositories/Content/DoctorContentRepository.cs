using MediConnect.API.Data;
using MediConnect.API.Models.Content;
using MediConnect.API.ViewModels.Content;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Content;

public class DoctorContentRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public DoctorContentRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    private const string ContentColumns = @"
c.ContentId, c.DoctorId, c.CategoryId, cat.CategoryName, blog.BlogCategoryId, blog.BlogCategoryName,
c.Title, c.Slug, c.Description,
c.ContentType, c.Visibility, c.ContentStatus, c.ThumbnailPath, c.AllowDownload, c.PublishedAt,
c.CreatedBy, c.CreatedAt, c.ModifiedBy, c.ModifiedAt, c.IsDeleted, c.RowVersion,
c.ExternalVideoUrl, c.SortOrder, c.ImageAltText";

    private const string ContentJoins = @"
FROM dbo.Contents c
LEFT JOIN dbo.ContentCategories cat ON cat.CategoryId = c.CategoryId
OUTER APPLY (
    SELECT TOP 1 bp.BlogCategoryId, COALESCE(bc.CategoryName, bp.CategoryName) AS BlogCategoryName
    FROM dbo.BlogPosts bp
    LEFT JOIN dbo.BlogCategories bc ON bc.BlogCategoryId = bp.BlogCategoryId
    WHERE bp.ContentId = c.ContentId
    ORDER BY bp.BlogPostId DESC
) blog";

    public async Task<List<DoctorContentVM>> GetAllAsync(ContentFilterVM filter)
    {
        var list = new List<DoctorContentVM>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        var sql = $@"
SELECT {ContentColumns}
{ContentJoins}
WHERE c.IsDeleted = 0";

        if (filter.DoctorId.HasValue)
        {
            sql += " AND c.DoctorId = @DoctorId";
        }
        if (filter.CategoryId.HasValue)
        {
            sql += " AND c.CategoryId = @CategoryId";
        }
        if (!string.IsNullOrWhiteSpace(filter.ContentType))
        {
            sql += " AND c.ContentType = @ContentType";
        }
        if (!string.IsNullOrWhiteSpace(filter.ContentStatus))
        {
            sql += " AND c.ContentStatus = @ContentStatus";
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            sql += @" AND (c.Title LIKE @Search ESCAPE '\' OR c.Description LIKE @Search ESCAPE '\')";
        }
        sql += " ORDER BY c.CreatedAt DESC";

        using var command = new SqlCommand(sql, connection);
        AddFilterParameters(command, filter);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(Map(reader));
        }
        return list;
    }

    public async Task<DoctorContentVM?> GetByIdAsync(long contentId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand($@"
SELECT {ContentColumns}
{ContentJoins}
WHERE c.ContentId = @ContentId AND c.IsDeleted = 0", connection);
        command.Parameters.AddWithValue("@ContentId", contentId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return Map(reader);
    }

    /// <summary>
    /// Checks whether a slug is already in use. Soft-deleted rows ARE included so a
    /// slug cannot be reused while a deleted record still holds it. Returns the
    /// conflicting ContentId when one exists, otherwise null.
    /// </summary>
    public async Task<long?> GetConflictingContentIdBySlugAsync(string slug, long? excludeContentId = null)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        var sql = @"
SELECT TOP (1) ContentId
FROM dbo.Contents
WHERE Slug = @Slug
  AND (@ExcludeContentId IS NULL OR ContentId <> @ExcludeContentId)";
        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Slug", slug);
        command.Parameters.AddWithValue("@ExcludeContentId", (object?)excludeContentId ?? DBNull.Value);

        var result = await command.ExecuteScalarAsync();
        return result == null || result == DBNull.Value ? null : Convert.ToInt64(result);
    }

    public async Task<List<DoctorContentVM>> GetByDoctorIdAsync(int doctorId, ContentFilterVM filter)
    {
        filter = new ContentFilterVM
        {
            Search = filter.Search,
            CategoryId = filter.CategoryId,
            ContentType = filter.ContentType,
            ContentStatus = filter.ContentStatus,
            DoctorId = doctorId
        };
        return await GetAllAsync(filter);
    }

    public async Task<long> CreateAsync(ContentItem content)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
INSERT INTO dbo.Contents
(DoctorId, CategoryId, Title, Slug, Description, ContentType, Visibility, ContentStatus,
 ThumbnailPath, AllowDownload, PublishedAt, CreatedBy, IsDeleted, ExternalVideoUrl, SortOrder, ImageAltText)
OUTPUT INSERTED.ContentId
VALUES
(@DoctorId, @CategoryId, @Title, @Slug, @Description, @ContentType, @Visibility, @ContentStatus,
 @ThumbnailPath, @AllowDownload, @PublishedAt, @CreatedBy, 0, @ExternalVideoUrl, @SortOrder, @ImageAltText)", connection);
        AddContentParameters(command, content);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt64(result);
    }

    /// <summary>Creates content and its first file atomically. Physical file must already exist on disk.</summary>
    public async Task<long> CreateWithFileAsync(ContentItem content, ContentFile file)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            long contentId;
            using (var command = new SqlCommand(@"
INSERT INTO dbo.Contents
(DoctorId, CategoryId, Title, Slug, Description, ContentType, Visibility, ContentStatus,
 ThumbnailPath, AllowDownload, PublishedAt, CreatedBy, IsDeleted, ExternalVideoUrl, SortOrder, ImageAltText)
OUTPUT INSERTED.ContentId
VALUES
(@DoctorId, @CategoryId, @Title, @Slug, @Description, @ContentType, @Visibility, @ContentStatus,
 @ThumbnailPath, @AllowDownload, @PublishedAt, @CreatedBy, 0, @ExternalVideoUrl, @SortOrder, @ImageAltText)", connection, transaction))
            {
                AddContentParameters(command, content);
                contentId = Convert.ToInt64(await command.ExecuteScalarAsync());
            }

            file.ContentId = contentId;
            await InsertFileAsync(connection, transaction, file);
            await transaction.CommitAsync();
            return contentId;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> UpdateAsync(ContentItem content, byte[] expectedRowVersion)
    {
        if (expectedRowVersion == null || expectedRowVersion.Length == 0)
        {
            throw new ArgumentException("RowVersion is required for update operations.", nameof(expectedRowVersion));
        }

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        var sql = @"
UPDATE dbo.Contents
SET Title = @Title, Slug = @Slug, CategoryId = @CategoryId, Description = @Description,
    ContentType = @ContentType, Visibility = @Visibility, ContentStatus = @ContentStatus,
    PublishedAt = CASE WHEN @ContentStatus = 'Published' THEN COALESCE(PublishedAt, SYSUTCDATETIME()) ELSE NULL END,
    ThumbnailPath = @ThumbnailPath,
    AllowDownload = @AllowDownload, ExternalVideoUrl = @ExternalVideoUrl, SortOrder = @SortOrder, ImageAltText = @ImageAltText,
    ModifiedBy = @ModifiedBy, ModifiedAt = SYSUTCDATETIME()
WHERE ContentId = @ContentId AND IsDeleted = 0
  AND RowVersion = @RowVersion";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Title", content.Title);
        command.Parameters.AddWithValue("@Slug", (object?)content.Slug ?? DBNull.Value);
        command.Parameters.AddWithValue("@CategoryId", (object?)content.CategoryId ?? DBNull.Value);
        command.Parameters.AddWithValue("@Description", (object?)content.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("@ContentType", content.ContentType);
        command.Parameters.AddWithValue("@Visibility", content.Visibility);
        command.Parameters.AddWithValue("@ContentStatus", string.IsNullOrWhiteSpace(content.ContentStatus) ? "Draft" : content.ContentStatus);
        command.Parameters.AddWithValue("@ThumbnailPath", (object?)content.ThumbnailPath ?? DBNull.Value);
        command.Parameters.AddWithValue("@AllowDownload", content.AllowDownload);
        command.Parameters.AddWithValue("@ExternalVideoUrl", (object?)content.ExternalVideoUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@SortOrder", content.SortOrder);
        command.Parameters.AddWithValue("@ImageAltText", (object?)content.ImageAltText ?? DBNull.Value);
        command.Parameters.AddWithValue("@ModifiedBy", (object?)content.ModifiedBy ?? DBNull.Value);
        command.Parameters.AddWithValue("@ContentId", content.ContentId);
        var rowVersionParam = command.Parameters.Add("@RowVersion", System.Data.SqlDbType.VarBinary, 8);
        rowVersionParam.Value = expectedRowVersion;

        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(long contentId, int modifiedBy, byte[] expectedRowVersion)
    {
        if (expectedRowVersion == null || expectedRowVersion.Length == 0)
        {
            throw new ArgumentException("RowVersion is required for delete operations.", nameof(expectedRowVersion));
        }

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            var sql = @"
UPDATE dbo.Contents
SET IsDeleted = 1, ModifiedBy = @ModifiedBy, ModifiedAt = SYSUTCDATETIME()
WHERE ContentId = @ContentId AND IsDeleted = 0
  AND RowVersion = @RowVersion";

            int affected;
            using (var command = new SqlCommand(sql, connection, transaction))
            {
                command.Parameters.AddWithValue("@ModifiedBy", modifiedBy);
                command.Parameters.AddWithValue("@ContentId", contentId);
                var rowVersionParam = command.Parameters.Add("@RowVersion", System.Data.SqlDbType.VarBinary, 8);
                rowVersionParam.Value = expectedRowVersion;
                affected = await command.ExecuteNonQueryAsync();
            }
            if (affected == 0)
            {
                await transaction.RollbackAsync();
                return false;
            }

            using (var command = new SqlCommand(@"
UPDATE dbo.ContentFiles SET IsDeleted = 1
WHERE ContentId = @ContentId AND IsDeleted = 0", connection, transaction))
            {
                command.Parameters.AddWithValue("@ContentId", contentId);
                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> PublishAsync(long contentId, int modifiedBy, byte[] expectedRowVersion)
    {
        return await SetStatusAsync(contentId, "Published", modifiedBy, expectedRowVersion, publish: true);
    }

    public async Task<bool> UnpublishAsync(long contentId, int modifiedBy, byte[] expectedRowVersion)
    {
        return await SetStatusAsync(contentId, "Draft", modifiedBy, expectedRowVersion, publish: false);
    }

    private async Task<bool> SetStatusAsync(long contentId, string status, int modifiedBy, byte[] expectedRowVersion, bool publish)
    {
        if (expectedRowVersion == null || expectedRowVersion.Length == 0)
        {
            throw new ArgumentException("RowVersion is required for publish/unpublish operations.", nameof(expectedRowVersion));
        }

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        var sql = @"
UPDATE dbo.Contents
SET ContentStatus = @ContentStatus,
    PublishedAt = " + (publish ? "COALESCE(PublishedAt, SYSUTCDATETIME())" : "NULL") + @",
    ModifiedBy = @ModifiedBy, ModifiedAt = SYSUTCDATETIME()
WHERE ContentId = @ContentId AND IsDeleted = 0
  AND RowVersion = @RowVersion";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@ContentStatus", status);
        command.Parameters.AddWithValue("@ModifiedBy", modifiedBy);
        command.Parameters.AddWithValue("@ContentId", contentId);
        var rowVersionParam = command.Parameters.Add("@RowVersion", System.Data.SqlDbType.VarBinary, 8);
        rowVersionParam.Value = expectedRowVersion;

        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<List<DoctorContentVM>> GetPublicGalleryAsync(string contentType)
    {
        var list = new List<DoctorContentVM>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand($@"
SELECT {ContentColumns}
{ContentJoins}
WHERE c.IsDeleted = 0
  AND c.ContentStatus = 'Published'
  AND c.Visibility = 'Public'
  AND c.ContentType = @ContentType
ORDER BY c.PublishedAt DESC, c.CreatedAt DESC, c.ContentId DESC", connection);
        command.Parameters.AddWithValue("@ContentType", contentType);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(Map(reader));
        }
        return list;
    }

    public async Task<List<ContentCategoryVM>> GetCategoriesAsync()
    {
        var list = new List<ContentCategoryVM>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT CategoryId, CategoryName, Description, IsActive
FROM dbo.ContentCategories
WHERE IsActive = 1
ORDER BY CategoryName", connection);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new ContentCategoryVM
            {
                CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
            });
        }
        return list;
    }

    public async Task<bool> CategoryExistsActiveAsync(int categoryId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.ContentCategories WHERE CategoryId = @CategoryId AND IsActive = 1) THEN 1 ELSE 0 END", connection);
        command.Parameters.AddWithValue("@CategoryId", categoryId);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task<List<ContentFile>> GetContentFilesAsync(long contentId)
    {
        var list = new List<ContentFile>();
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT FileId, ContentId, OriginalFileName, StoredFileName, StorageProvider, StorageKey, FileExtension,
       MimeType, FileSizeBytes, FileChecksum, IsPrimary, UploadedBy, UploadedAt, IsDeleted
FROM dbo.ContentFiles
WHERE ContentId = @ContentId AND IsDeleted = 0
ORDER BY IsPrimary DESC, UploadedAt ASC", connection);
        command.Parameters.AddWithValue("@ContentId", contentId);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(MapFile(reader));
        }
        return list;
    }

    public async Task<ContentFile?> GetContentFileAsync(long contentId, long fileId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var command = new SqlCommand(@"
SELECT FileId, ContentId, OriginalFileName, StoredFileName, StorageProvider, StorageKey, FileExtension,
       MimeType, FileSizeBytes, FileChecksum, IsPrimary, UploadedBy, UploadedAt, IsDeleted
FROM dbo.ContentFiles
WHERE ContentId = @ContentId AND FileId = @FileId AND IsDeleted = 0", connection);
        command.Parameters.AddWithValue("@ContentId", contentId);
        command.Parameters.AddWithValue("@FileId", fileId);

        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return MapFile(reader);
    }

    public async Task<long> AddContentFileAsync(ContentFile file, bool makePrimary)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            if (makePrimary)
            {
                using var unset = new SqlCommand(@"
UPDATE dbo.ContentFiles SET IsPrimary = 0
WHERE ContentId = @ContentId AND IsPrimary = 1 AND IsDeleted = 0", connection, transaction);
                unset.Parameters.AddWithValue("@ContentId", file.ContentId);
                await unset.ExecuteNonQueryAsync();
                file.IsPrimary = true;
            }
            var id = await InsertFileAsync(connection, transaction, file);
            await transaction.CommitAsync();
            return id;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> DeleteContentFileAsync(long contentId, long fileId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
        using var command = new SqlCommand(@"
UPDATE dbo.ContentFiles SET IsDeleted = 1
WHERE ContentId = @ContentId AND FileId = @FileId AND IsDeleted = 0", connection, transaction);
        command.Parameters.AddWithValue("@ContentId", contentId);
        command.Parameters.AddWithValue("@FileId", fileId);
        var affected = await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        return affected > 0;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<HashSet<string>> GetActiveLocalStorageKeysAsync()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT DISTINCT f.StorageKey
FROM dbo.ContentFiles f
INNER JOIN dbo.Contents c ON c.ContentId = f.ContentId
WHERE f.IsDeleted = 0 AND c.IsDeleted = 0 AND f.StorageProvider = 'Local'", connection);
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0)) keys.Add(reader.GetString(0).Replace('\\', '/'));
        }
        return keys;
    }

    public async Task<bool> IsStorageKeyReferencedByActiveRecordAsync(string storageKey)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(@"
SELECT CASE WHEN EXISTS
(
    SELECT 1
    FROM dbo.ContentFiles f
    INNER JOIN dbo.Contents c ON c.ContentId = f.ContentId
    WHERE f.StorageKey = @StorageKey AND f.StorageProvider = 'Local'
      AND f.IsDeleted = 0 AND c.IsDeleted = 0
) THEN 1 ELSE 0 END", connection);
        command.Parameters.Add("@StorageKey", System.Data.SqlDbType.NVarChar, 500).Value = storageKey;
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    /// <summary>
    /// Ensures only one primary file exists per content. Unsets every other primary
    /// flag for the content and marks the specified file as primary, all within a
    /// single transaction.
    /// </summary>
    public async Task<bool> SetPrimaryFileAsync(long contentId, long fileId)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            using (var unset = new SqlCommand(@"
UPDATE dbo.ContentFiles SET IsPrimary = 0
WHERE ContentId = @ContentId AND IsPrimary = 1 AND IsDeleted = 0", connection, transaction))
            {
                unset.Parameters.AddWithValue("@ContentId", contentId);
                await unset.ExecuteNonQueryAsync();
            }

            using (var set = new SqlCommand(@"
UPDATE dbo.ContentFiles SET IsPrimary = 1
WHERE ContentId = @ContentId AND FileId = @FileId AND IsDeleted = 0", connection, transaction))
            {
                set.Parameters.AddWithValue("@ContentId", contentId);
                set.Parameters.AddWithValue("@FileId", fileId);
                var affected = await set.ExecuteNonQueryAsync();
                if (affected == 0)
                {
                    await transaction.RollbackAsync();
                    return false;
                }
            }

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static async Task<long> InsertFileAsync(SqlConnection connection, SqlTransaction transaction, ContentFile file)
    {
        using var command = new SqlCommand(@"
INSERT INTO dbo.ContentFiles
(ContentId, OriginalFileName, StoredFileName, StorageProvider, StorageKey, FileExtension, MimeType,
 FileSizeBytes, FileChecksum, IsPrimary, UploadedBy, UploadedAt, IsDeleted)
OUTPUT INSERTED.FileId
VALUES
(@ContentId, @OriginalFileName, @StoredFileName, @StorageProvider, @StorageKey, @FileExtension, @MimeType,
 @FileSizeBytes, @FileChecksum, @IsPrimary, @UploadedBy, SYSUTCDATETIME(), 0)", connection, transaction);

        command.Parameters.AddWithValue("@ContentId", file.ContentId);
        command.Parameters.AddWithValue("@OriginalFileName", file.OriginalFileName);
        command.Parameters.AddWithValue("@StoredFileName", file.StoredFileName);
        command.Parameters.AddWithValue("@StorageProvider", file.StorageProvider);
        command.Parameters.AddWithValue("@StorageKey", file.StorageKey);
        command.Parameters.AddWithValue("@FileExtension", (object?)file.FileExtension ?? DBNull.Value);
        command.Parameters.AddWithValue("@MimeType", file.MimeType);
        command.Parameters.AddWithValue("@FileSizeBytes", file.FileSizeBytes);
        command.Parameters.AddWithValue("@FileChecksum", (object?)file.FileChecksum ?? DBNull.Value);
        command.Parameters.AddWithValue("@IsPrimary", file.IsPrimary);
        command.Parameters.AddWithValue("@UploadedBy", file.UploadedBy);

        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static void AddContentParameters(SqlCommand command, ContentItem content)
    {
        command.Parameters.AddWithValue("@DoctorId", content.DoctorId);
        command.Parameters.AddWithValue("@CategoryId", (object?)content.CategoryId ?? DBNull.Value);
        command.Parameters.AddWithValue("@Title", content.Title);
        command.Parameters.AddWithValue("@Slug", (object?)content.Slug ?? DBNull.Value);
        command.Parameters.AddWithValue("@Description", (object?)content.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("@ContentType", content.ContentType);
        command.Parameters.AddWithValue("@Visibility", content.Visibility);
        command.Parameters.AddWithValue("@ContentStatus", content.ContentStatus);
        command.Parameters.AddWithValue("@ThumbnailPath", (object?)content.ThumbnailPath ?? DBNull.Value);
        command.Parameters.AddWithValue("@AllowDownload", content.AllowDownload);
        command.Parameters.AddWithValue("@PublishedAt", (object?)content.PublishedAt ?? DBNull.Value);
        command.Parameters.AddWithValue("@CreatedBy", content.CreatedBy);
        command.Parameters.AddWithValue("@ExternalVideoUrl", (object?)content.ExternalVideoUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("@SortOrder", content.SortOrder);
        command.Parameters.AddWithValue("@ImageAltText", (object?)content.ImageAltText ?? DBNull.Value);
    }

    private static void AddFilterParameters(SqlCommand command, ContentFilterVM filter)
    {
        if (filter.DoctorId.HasValue)
        {
            command.Parameters.AddWithValue("@DoctorId", filter.DoctorId.Value);
        }
        if (filter.CategoryId.HasValue)
        {
            command.Parameters.AddWithValue("@CategoryId", filter.CategoryId.Value);
        }
        if (!string.IsNullOrWhiteSpace(filter.ContentType))
        {
            command.Parameters.AddWithValue("@ContentType", filter.ContentType);
        }
        if (!string.IsNullOrWhiteSpace(filter.ContentStatus))
        {
            command.Parameters.AddWithValue("@ContentStatus", filter.ContentStatus);
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var escaped = filter.Search.Trim()
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_")
                .Replace("[", "\\[");
            command.Parameters.AddWithValue("@Search", "%" + escaped + "%");
        }
    }

    private static DoctorContentVM Map(SqlDataReader reader)
    {
        var rowVersion = reader.GetValue(reader.GetOrdinal("RowVersion")) as byte[];
        return new DoctorContentVM
        {
            ContentId = reader.GetInt64(reader.GetOrdinal("ContentId")),
            DoctorId = reader.GetInt32(reader.GetOrdinal("DoctorId")),
            CategoryId = reader.IsDBNull(reader.GetOrdinal("CategoryId")) ? null : reader.GetInt32(reader.GetOrdinal("CategoryId")),
            CategoryName = reader.IsDBNull(reader.GetOrdinal("CategoryName")) ? null : reader.GetString(reader.GetOrdinal("CategoryName")),
            BlogCategoryId = HasColumn(reader, "BlogCategoryId") && !reader.IsDBNull(reader.GetOrdinal("BlogCategoryId")) ? reader.GetInt32(reader.GetOrdinal("BlogCategoryId")) : null,
            BlogCategoryName = HasColumn(reader, "BlogCategoryName") && !reader.IsDBNull(reader.GetOrdinal("BlogCategoryName")) ? reader.GetString(reader.GetOrdinal("BlogCategoryName")) : null,
            Title = reader.GetString(reader.GetOrdinal("Title")),
            Slug = reader.IsDBNull(reader.GetOrdinal("Slug")) ? null : reader.GetString(reader.GetOrdinal("Slug")),
            Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
            ContentType = reader.GetString(reader.GetOrdinal("ContentType")),
            Visibility = reader.GetString(reader.GetOrdinal("Visibility")),
            ContentStatus = reader.GetString(reader.GetOrdinal("ContentStatus")),
            ThumbnailPath = reader.IsDBNull(reader.GetOrdinal("ThumbnailPath")) ? null : reader.GetString(reader.GetOrdinal("ThumbnailPath")),
            AllowDownload = reader.GetBoolean(reader.GetOrdinal("AllowDownload")),
            PublishedAt = reader.IsDBNull(reader.GetOrdinal("PublishedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("PublishedAt")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
            ModifiedAt = reader.IsDBNull(reader.GetOrdinal("ModifiedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("ModifiedAt")),
            RowVersion = rowVersion == null ? null : Convert.ToBase64String(rowVersion),
            ExternalVideoUrl = HasColumn(reader, "ExternalVideoUrl") && !reader.IsDBNull(reader.GetOrdinal("ExternalVideoUrl")) ? reader.GetString(reader.GetOrdinal("ExternalVideoUrl")) : null,
            SortOrder = HasColumn(reader, "SortOrder") && !reader.IsDBNull(reader.GetOrdinal("SortOrder")) ? reader.GetInt32(reader.GetOrdinal("SortOrder")) : 0,
            ImageAltText = HasColumn(reader, "ImageAltText") && !reader.IsDBNull(reader.GetOrdinal("ImageAltText")) ? reader.GetString(reader.GetOrdinal("ImageAltText")) : null,
            CreatedBy = HasColumn(reader, "CreatedBy") && !reader.IsDBNull(reader.GetOrdinal("CreatedBy")) ? reader.GetInt32(reader.GetOrdinal("CreatedBy")) : 0
        };
    }

    private static ContentFile MapFile(SqlDataReader reader)
    {
        return new ContentFile
        {
            FileId = reader.GetInt64(reader.GetOrdinal("FileId")),
            ContentId = reader.GetInt64(reader.GetOrdinal("ContentId")),
            OriginalFileName = reader.GetString(reader.GetOrdinal("OriginalFileName")),
            StoredFileName = reader.GetString(reader.GetOrdinal("StoredFileName")),
            StorageProvider = reader.GetString(reader.GetOrdinal("StorageProvider")),
            StorageKey = reader.GetString(reader.GetOrdinal("StorageKey")),
            FileExtension = reader.IsDBNull(reader.GetOrdinal("FileExtension")) ? null : reader.GetString(reader.GetOrdinal("FileExtension")),
            MimeType = reader.GetString(reader.GetOrdinal("MimeType")),
            FileSizeBytes = reader.GetInt64(reader.GetOrdinal("FileSizeBytes")),
            FileChecksum = reader.IsDBNull(reader.GetOrdinal("FileChecksum")) ? null : reader.GetString(reader.GetOrdinal("FileChecksum")),
            IsPrimary = reader.GetBoolean(reader.GetOrdinal("IsPrimary")),
            UploadedBy = reader.GetInt32(reader.GetOrdinal("UploadedBy")),
            UploadedAt = reader.GetDateTime(reader.GetOrdinal("UploadedAt")),
            IsDeleted = reader.GetBoolean(reader.GetOrdinal("IsDeleted"))
        };
    }

    private static bool HasColumn(SqlDataReader reader, string columnName)
    {
        for (int i = 0; i < reader.FieldCount; i++)
            if (reader.GetName(i).Equals(columnName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
