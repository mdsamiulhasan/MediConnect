using MediConnect.API.Data;
using MediConnect.API.Models.Blog;
using Microsoft.Data.SqlClient;
using System.Data;

namespace MediConnect.API.Repositories.Blog;

public class BlogRepository
{
    private readonly DbConnectionFactory _factory;
    public BlogRepository(DbConnectionFactory factory) { _factory = factory; }

    public async Task<List<BlogCategory>> GetActiveCategoriesAsync()
    {
        var list = new List<BlogCategory>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT BlogCategoryId, CategoryName, Slug, IsActive, SortOrder
FROM dbo.BlogCategories
WHERE IsActive = 1
ORDER BY SortOrder, CategoryName", conn);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new BlogCategory
            {
                BlogCategoryId = r.GetInt32(0),
                CategoryName = r.GetString(1),
                Slug = r.IsDBNull(2) ? null : r.GetString(2),
                IsActive = r.GetBoolean(3),
                SortOrder = r.GetInt32(4)
            });
        }
        return list;
    }

    public async Task<List<(BlogCategory Category, int PostCount)>> GetActiveCategoriesWithPublishedCountAsync()
    {
        var list = new List<(BlogCategory, int)>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT c.BlogCategoryId, c.CategoryName, c.Slug, c.IsActive, c.SortOrder,
       COUNT(b.BlogPostId) AS PostCount
FROM dbo.BlogCategories c
LEFT JOIN dbo.BlogPosts b
    ON b.BlogCategoryId = c.BlogCategoryId
   AND b.Status = 'Published'
WHERE c.IsActive = 1
GROUP BY c.BlogCategoryId, c.CategoryName, c.Slug, c.IsActive, c.SortOrder
ORDER BY c.SortOrder, c.CategoryName", conn);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add((new BlogCategory
            {
                BlogCategoryId = r.GetInt32(0),
                CategoryName = r.GetString(1),
                Slug = r.IsDBNull(2) ? null : r.GetString(2),
                IsActive = r.GetBoolean(3),
                SortOrder = r.GetInt32(4)
            }, r.GetInt32(5)));
        }
        return list;
    }

    public async Task<(List<BlogPost> Items, int TotalCount)> GetPublishedPagedAsync(string? search, int? categoryId, int page, int pageSize)
    {
        var list = new List<BlogPost>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();

        var where = @"
WHERE b.Status = 'Published'
  AND (@CategoryId IS NULL OR b.BlogCategoryId = @CategoryId)
  AND (
        @Search IS NULL
        OR b.Title LIKE @Search
        OR ISNULL(b.Summary, '') LIKE @Search
        OR ISNULL(b.Body, '') LIKE @Search
        OR ISNULL(b.CategoryName, '') LIKE @Search
      )";

        using (var countCmd = new SqlCommand($@"
SELECT COUNT(1)
FROM dbo.BlogPosts b
{where}", conn))
        {
            BindSearchParams(countCmd, search, categoryId);
            // total
            var totalObj = await countCmd.ExecuteScalarAsync();
            var total = Convert.ToInt32(totalObj);

            using var cmd = new SqlCommand($@"
SELECT
    b.BlogPostId, b.ContentId, b.DoctorId, b.BlogCategoryId,
    COALESCE(c.CategoryName, b.CategoryName) AS CategoryName,
    b.Title, b.Slug, b.Summary, b.Body,
    COALESCE(NULLIF(LTRIM(RTRIM(b.FeaturedImagePath)), ''),
        (SELECT TOP 1 '/api/doctor-contents/' + CONVERT(varchar(20), b.ContentId) + '/files/' + CONVERT(varchar(20), f.FileId)
         FROM dbo.ContentFiles f
         WHERE f.ContentId = b.ContentId AND f.IsDeleted = 0
         ORDER BY f.IsPrimary DESC, f.UploadedAt ASC, f.FileId ASC)) AS FeaturedImagePath,
    b.FeaturedImageAltText, b.Status, b.PublishedAt,
    b.AuthorName, b.SeoTitle, b.SeoDescription, b.CreatedAt
FROM dbo.BlogPosts b
LEFT JOIN dbo.BlogCategories c ON c.BlogCategoryId = b.BlogCategoryId
{where}
ORDER BY COALESCE(b.PublishedAt, b.CreatedAt) DESC, b.BlogPostId DESC
OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY", conn);
            BindSearchParams(cmd, search, categoryId);
            cmd.Parameters.AddWithValue("@Offset", (page - 1) * pageSize);
            cmd.Parameters.AddWithValue("@PageSize", pageSize);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) list.Add(Map(r));
            return (list, total);
        }
    }

    public async Task<List<BlogPost>> GetPublishedAsync(int take = 12)
    {
        var (items, _) = await GetPublishedPagedAsync(null, null, 1, take);
        return items;
    }

    public async Task<BlogPost?> GetPublishedBySlugAsync(string slug)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT TOP 1
    b.BlogPostId, b.ContentId, b.DoctorId, b.BlogCategoryId,
    COALESCE(c.CategoryName, b.CategoryName) AS CategoryName,
    b.Title, b.Slug, b.Summary, b.Body,
    COALESCE(NULLIF(LTRIM(RTRIM(b.FeaturedImagePath)), ''),
        (SELECT TOP 1 '/api/doctor-contents/' + CONVERT(varchar(20), b.ContentId) + '/files/' + CONVERT(varchar(20), f.FileId)
         FROM dbo.ContentFiles f
         WHERE f.ContentId = b.ContentId AND f.IsDeleted = 0
         ORDER BY f.IsPrimary DESC, f.UploadedAt ASC, f.FileId ASC)) AS FeaturedImagePath,
    b.FeaturedImageAltText, b.Status, b.PublishedAt,
    b.AuthorName, b.SeoTitle, b.SeoDescription, b.CreatedAt
FROM dbo.BlogPosts b
LEFT JOIN dbo.BlogCategories c ON c.BlogCategoryId = b.BlogCategoryId
WHERE b.Status = 'Published' AND b.Slug = @Slug", conn);
        cmd.Parameters.AddWithValue("@Slug", slug);
        using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<List<BlogPost>> GetRelatedPublishedAsync(int? categoryId, long excludeBlogPostId, int take = 3)
    {
        var list = new List<BlogPost>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT TOP (@Take)
    b.BlogPostId, b.ContentId, b.DoctorId, b.BlogCategoryId,
    COALESCE(c.CategoryName, b.CategoryName) AS CategoryName,
    b.Title, b.Slug, b.Summary, b.Body,
    COALESCE(NULLIF(LTRIM(RTRIM(b.FeaturedImagePath)), ''),
        (SELECT TOP 1 '/api/doctor-contents/' + CONVERT(varchar(20), b.ContentId) + '/files/' + CONVERT(varchar(20), f.FileId)
         FROM dbo.ContentFiles f
         WHERE f.ContentId = b.ContentId AND f.IsDeleted = 0
         ORDER BY f.IsPrimary DESC, f.UploadedAt ASC, f.FileId ASC)) AS FeaturedImagePath,
    b.FeaturedImageAltText, b.Status, b.PublishedAt,
    b.AuthorName, b.SeoTitle, b.SeoDescription, b.CreatedAt
FROM dbo.BlogPosts b
LEFT JOIN dbo.BlogCategories c ON c.BlogCategoryId = b.BlogCategoryId
WHERE b.Status = 'Published'
  AND b.BlogPostId <> @ExcludeId
  AND (@CategoryId IS NULL OR b.BlogCategoryId = @CategoryId)
ORDER BY CASE WHEN @CategoryId IS NOT NULL AND b.BlogCategoryId = @CategoryId THEN 0 ELSE 1 END,
         COALESCE(b.PublishedAt, b.CreatedAt) DESC, b.BlogPostId DESC", conn);
        cmd.Parameters.AddWithValue("@Take", take);
        cmd.Parameters.AddWithValue("@ExcludeId", excludeBlogPostId);
        cmd.Parameters.AddWithValue("@CategoryId", (object?)categoryId ?? DBNull.Value);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<List<BlogPost>> GetPublishedForSitemapAsync()
    {
        var list = new List<BlogPost>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT
    b.BlogPostId, b.ContentId, b.DoctorId, b.BlogCategoryId,
    COALESCE(c.CategoryName, b.CategoryName) AS CategoryName,
    b.Title, b.Slug, b.Summary, b.Body,
    COALESCE(NULLIF(LTRIM(RTRIM(b.FeaturedImagePath)), ''),
        (SELECT TOP 1 '/api/doctor-contents/' + CONVERT(varchar(20), b.ContentId) + '/files/' + CONVERT(varchar(20), f.FileId)
         FROM dbo.ContentFiles f
         WHERE f.ContentId = b.ContentId AND f.IsDeleted = 0
         ORDER BY f.IsPrimary DESC, f.UploadedAt ASC, f.FileId ASC)) AS FeaturedImagePath,
    b.FeaturedImageAltText, b.Status, b.PublishedAt,
    b.AuthorName, b.SeoTitle, b.SeoDescription, b.CreatedAt
FROM dbo.BlogPosts b
LEFT JOIN dbo.BlogCategories c ON c.BlogCategoryId = b.BlogCategoryId
WHERE b.Status = 'Published'
ORDER BY COALESCE(b.PublishedAt, b.CreatedAt) DESC, b.BlogPostId DESC", conn);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<BlogPost?> GetByContentIdAsync(long contentId)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT TOP 1
    b.BlogPostId, b.ContentId, b.DoctorId, b.BlogCategoryId,
    COALESCE(c.CategoryName, b.CategoryName) AS CategoryName,
    b.Title, b.Slug, b.Summary, b.Body,
    COALESCE(NULLIF(LTRIM(RTRIM(b.FeaturedImagePath)), ''),
        (SELECT TOP 1 '/api/doctor-contents/' + CONVERT(varchar(20), b.ContentId) + '/files/' + CONVERT(varchar(20), f.FileId)
         FROM dbo.ContentFiles f
         WHERE f.ContentId = b.ContentId AND f.IsDeleted = 0
         ORDER BY f.IsPrimary DESC, f.UploadedAt ASC, f.FileId ASC)) AS FeaturedImagePath,
    b.FeaturedImageAltText, b.Status, b.PublishedAt,
    b.AuthorName, b.SeoTitle, b.SeoDescription, b.CreatedAt
FROM dbo.BlogPosts b
LEFT JOIN dbo.BlogCategories c ON c.BlogCategoryId = b.BlogCategoryId
WHERE b.ContentId = @ContentId", conn);
        cmd.Parameters.AddWithValue("@ContentId", contentId);
        using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<long> UpsertForContentAsync(BlogPost post, SqlConnection? externalConn = null, SqlTransaction? externalTx = null)
    {
        var ownsConnection = externalConn == null;
        var conn = externalConn ?? _factory.GetConnection();
        if (ownsConnection) await conn.OpenAsync();
        try
        {
            BlogPost? existing = null;
            using (var find = new SqlCommand(@"SELECT TOP 1 BlogPostId, FeaturedImageAltText FROM dbo.BlogPosts WHERE ContentId = @ContentId", conn, externalTx))
            {
                find.Parameters.AddWithValue("@ContentId", (object?)post.ContentId ?? DBNull.Value);
                using var fr = await find.ExecuteReaderAsync();
                if (await fr.ReadAsync()) existing = new BlogPost { BlogPostId = fr.GetInt64(0), FeaturedImageAltText = fr.IsDBNull(1) ? null : fr.GetString(1) };
            }

            if (existing != null)
            {
                using var upd = new SqlCommand(@"
UPDATE dbo.BlogPosts
SET DoctorId = @DoctorId,
    BlogCategoryId = @BlogCategoryId,
    CategoryName = @CategoryName,
    Title = @Title,
    Slug = @Slug,
    Summary = @Summary,
    Body = @Body,
    FeaturedImagePath = @FeaturedImagePath,
    FeaturedImageAltText = COALESCE(@FeaturedImageAltText, FeaturedImageAltText),
    Status = @Status,
    PublishedAt = CASE WHEN @Status = 'Published' AND PublishedAt IS NULL THEN SYSUTCDATETIME()
                       WHEN @Status = 'Published' THEN PublishedAt
                       ELSE NULL END,
    AuthorName = @AuthorName,
    SeoTitle = @SeoTitle,
    SeoDescription = @SeoDescription,
    ModifiedAt = SYSUTCDATETIME()
WHERE BlogPostId = @BlogPostId", conn, externalTx);
                Bind(upd, post);
                upd.Parameters.AddWithValue("@BlogPostId", existing.BlogPostId);
                await upd.ExecuteNonQueryAsync();
                return existing.BlogPostId;
            }
            else
            {
                var slug = await EnsureUniqueSlugAsync(conn, externalTx, post.Slug, null);
                using var ins = new SqlCommand(@"
INSERT INTO dbo.BlogPosts
(ContentId, DoctorId, BlogCategoryId, CategoryName, Title, Slug, Summary, Body, FeaturedImagePath, FeaturedImageAltText, Status, PublishedAt, CreatedBy, CreatedAt, AuthorName, SeoTitle, SeoDescription)
OUTPUT INSERTED.BlogPostId
VALUES
(@ContentId, @DoctorId, @BlogCategoryId, @CategoryName, @Title, @Slug, @Summary, @Body, @FeaturedImagePath, @FeaturedImageAltText, @Status,
 CASE WHEN @Status='Published' THEN SYSUTCDATETIME() ELSE NULL END,
 COALESCE(@CreatedBy,
          (SELECT TOP (1) c.CreatedBy FROM dbo.Contents c WHERE c.ContentId = @ContentId),
          (SELECT TOP (1) UserId FROM dbo.AppUsers WHERE IsActive = 1 ORDER BY UserId)),
 SYSUTCDATETIME(), @AuthorName, @SeoTitle, @SeoDescription)", conn, externalTx);
                Bind(ins, post);
                ins.Parameters["@Slug"].Value = slug;
                ins.Parameters.AddWithValue("@CreatedBy",
                    (object?)post.CreatedBy
                    ?? DBNull.Value);
                var newId = Convert.ToInt64(await ins.ExecuteScalarAsync());
                return newId;
            }
        }
        finally
        {
            if (ownsConnection) conn.Dispose();
        }
    }

    public async Task DeleteByContentIdAsync(long contentId, SqlConnection? externalConn = null, SqlTransaction? externalTx = null)
    {
        var ownsConnection = externalConn == null;
        var conn = externalConn ?? _factory.GetConnection();
        if (ownsConnection) await conn.OpenAsync();
        try
        {
            using var cmd = new SqlCommand("DELETE FROM dbo.BlogPosts WHERE ContentId = @ContentId", conn, externalTx);
            cmd.Parameters.AddWithValue("@ContentId", contentId);
            await cmd.ExecuteNonQueryAsync();
        }
        finally { if (ownsConnection) conn.Dispose(); }
    }

    public async Task<string?> GetCategoryNameAsync(int? blogCategoryId)
    {
        if (!blogCategoryId.HasValue) return null;
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand("SELECT TOP 1 CategoryName FROM dbo.BlogCategories WHERE BlogCategoryId=@Id AND IsActive=1", conn);
        cmd.Parameters.AddWithValue("@Id", blogCategoryId.Value);
        var v = await cmd.ExecuteScalarAsync();
        return v == null || v == DBNull.Value ? null : (string)v;
    }

    private static void BindSearchParams(SqlCommand cmd, string? search, int? categoryId)
    {
        cmd.Parameters.AddWithValue("@CategoryId", (object?)categoryId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Search", string.IsNullOrWhiteSpace(search) ? DBNull.Value : $"%{search.Trim()}%");
    }

    private static void Bind(SqlCommand cmd, BlogPost post)
    {
        cmd.Parameters.AddWithValue("@ContentId", (object?)post.ContentId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@DoctorId", post.DoctorId);
        cmd.Parameters.AddWithValue("@BlogCategoryId", (object?)post.BlogCategoryId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CategoryName", (object?)post.CategoryName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Title", post.Title);
        cmd.Parameters.AddWithValue("@Slug", post.Slug);
        cmd.Parameters.AddWithValue("@Summary", (object?)post.Summary ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Body", post.Body ?? string.Empty);
        cmd.Parameters.AddWithValue("@FeaturedImagePath", (object?)post.FeaturedImagePath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FeaturedImageAltText", (object?)post.FeaturedImageAltText ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Status", post.Status);
        cmd.Parameters.AddWithValue("@AuthorName", (object?)post.AuthorName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SeoTitle", (object?)post.SeoTitle ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SeoDescription", (object?)post.SeoDescription ?? DBNull.Value);
    }

    private static async Task<string> EnsureUniqueSlugAsync(SqlConnection conn, SqlTransaction? tx, string baseSlug, long? excludeId)
    {
        var slug = string.IsNullOrWhiteSpace(baseSlug) ? "post" : baseSlug;
        var candidate = slug;
        var i = 1;
        while (true)
        {
            using var cmd = new SqlCommand(@"SELECT COUNT(1) FROM dbo.BlogPosts WHERE Slug=@Slug AND (@ExcludeId IS NULL OR BlogPostId<>@ExcludeId)", conn, tx);
            cmd.Parameters.AddWithValue("@Slug", candidate);
            cmd.Parameters.AddWithValue("@ExcludeId", (object?)excludeId ?? DBNull.Value);
            var exists = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
            if (!exists) return candidate;
            i++;
            candidate = slug + "-" + i;
        }
    }

    private static BlogPost Map(SqlDataReader r) => new()
    {
        BlogPostId = r.GetInt64(r.GetOrdinal("BlogPostId")),
        ContentId = r.IsDBNull(r.GetOrdinal("ContentId")) ? null : r.GetInt64(r.GetOrdinal("ContentId")),
        DoctorId = r.GetInt32(r.GetOrdinal("DoctorId")),
        BlogCategoryId = r.IsDBNull(r.GetOrdinal("BlogCategoryId")) ? null : r.GetInt32(r.GetOrdinal("BlogCategoryId")),
        CategoryName = r.IsDBNull(r.GetOrdinal("CategoryName")) ? null : r.GetString(r.GetOrdinal("CategoryName")),
        Title = r.GetString(r.GetOrdinal("Title")),
        Slug = r.GetString(r.GetOrdinal("Slug")),
        Summary = r.IsDBNull(r.GetOrdinal("Summary")) ? null : r.GetString(r.GetOrdinal("Summary")),
        Body = r.GetString(r.GetOrdinal("Body")),
        FeaturedImagePath = r.IsDBNull(r.GetOrdinal("FeaturedImagePath")) ? null : r.GetString(r.GetOrdinal("FeaturedImagePath")),
        FeaturedImageAltText = HasColumn(r, "FeaturedImageAltText") && !r.IsDBNull(r.GetOrdinal("FeaturedImageAltText")) ? r.GetString(r.GetOrdinal("FeaturedImageAltText")) : null,
        Status = r.GetString(r.GetOrdinal("Status")),
        PublishedAt = r.IsDBNull(r.GetOrdinal("PublishedAt")) ? null : r.GetDateTime(r.GetOrdinal("PublishedAt")),
        AuthorName = r.IsDBNull(r.GetOrdinal("AuthorName")) ? null : r.GetString(r.GetOrdinal("AuthorName")),
        SeoTitle = r.IsDBNull(r.GetOrdinal("SeoTitle")) ? null : r.GetString(r.GetOrdinal("SeoTitle")),
        SeoDescription = r.IsDBNull(r.GetOrdinal("SeoDescription")) ? null : r.GetString(r.GetOrdinal("SeoDescription")),
        CreatedAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
    };

    public async Task<List<BlogCategory>> GetAllCategoriesAsync()
    {
        var list = new List<BlogCategory>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"SELECT BlogCategoryId, CategoryName, Slug, IsActive, SortOrder FROM dbo.BlogCategories ORDER BY SortOrder, CategoryName, BlogCategoryId", conn);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            list.Add(new BlogCategory { BlogCategoryId = r.GetInt32(0), CategoryName = r.GetString(1), Slug = r.IsDBNull(2)?null:r.GetString(2), IsActive = r.GetBoolean(3), SortOrder = r.GetInt32(4) });
        return list;
    }

    public async Task<BlogCategory?> GetCategoryByIdAsync(int id)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"SELECT TOP 1 BlogCategoryId, CategoryName, Slug, IsActive, SortOrder FROM dbo.BlogCategories WHERE BlogCategoryId=@Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        return new BlogCategory { BlogCategoryId = r.GetInt32(0), CategoryName = r.GetString(1), Slug = r.IsDBNull(2)?null:r.GetString(2), IsActive = r.GetBoolean(3), SortOrder = r.GetInt32(4) };
    }

    public async Task<int> CreateCategoryAsync(BlogCategory c)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"INSERT INTO dbo.BlogCategories (CategoryName, Slug, IsActive, SortOrder) OUTPUT INSERTED.BlogCategoryId VALUES (@Name,@Slug,@IsActive,@SortOrder)", conn);
        cmd.Parameters.AddWithValue("@Name", c.CategoryName);
        cmd.Parameters.AddWithValue("@Slug", (object?)c.Slug ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@IsActive", c.IsActive);
        cmd.Parameters.AddWithValue("@SortOrder", c.SortOrder);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task<bool> UpdateCategoryAsync(BlogCategory c)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"UPDATE dbo.BlogCategories SET CategoryName=@Name, Slug=@Slug, IsActive=@IsActive, SortOrder=@SortOrder WHERE BlogCategoryId=@Id", conn);
        cmd.Parameters.AddWithValue("@Id", c.BlogCategoryId);
        cmd.Parameters.AddWithValue("@Name", c.CategoryName);
        cmd.Parameters.AddWithValue("@Slug", (object?)c.Slug ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@IsActive", c.IsActive);
        cmd.Parameters.AddWithValue("@SortOrder", c.SortOrder);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteCategoryAsync(int id)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"DELETE FROM dbo.BlogCategories WHERE BlogCategoryId=@Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        try { return await cmd.ExecuteNonQueryAsync() > 0; }
        catch (SqlException ex) when (ex.Number == 547) { return false; }
    }

    private static bool HasColumn(SqlDataReader reader, string columnName)
    {
        for (int i = 0; i < reader.FieldCount; i++)
            if (reader.GetName(i).Equals(columnName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}

