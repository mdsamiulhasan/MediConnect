using MediConnect.API.Data;
using MediConnect.API.Models.Contact;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Contact;

public class ContactMessageRepository
{
    private readonly DbConnectionFactory _factory;
    public ContactMessageRepository(DbConnectionFactory factory) { _factory = factory; }

    public async Task<List<ContactMessage>> GetAllAsync(string? search = null, DateTime? fromDate = null, DateTime? toDate = null, bool? isRead = null)
    {
        var list = new List<ContactMessage>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        var sql = @"
SELECT ContactMessageId, SenderName, SenderEmail, SenderPhone, Subject, Message, IsRead, CreatedAt
FROM dbo.ContactMessages
WHERE (@Search IS NULL OR SenderName LIKE @Search OR SenderEmail LIKE @Search OR SenderPhone LIKE @Search OR Subject LIKE @Search OR Message LIKE @Search)
  AND (@FromDate IS NULL OR CAST(CreatedAt AS date) >= @FromDate)
  AND (@ToDate IS NULL OR CAST(CreatedAt AS date) <= @ToDate)
  AND (@IsRead IS NULL OR IsRead = @IsRead)
ORDER BY CreatedAt DESC, ContactMessageId DESC";
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Search", string.IsNullOrWhiteSpace(search) ? DBNull.Value : $"%{search.Trim()}%");
        cmd.Parameters.AddWithValue("@FromDate", (object?)fromDate?.Date ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ToDate", (object?)toDate?.Date ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@IsRead", (object?)isRead ?? DBNull.Value);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    public async Task<ContactMessage?> GetByIdAsync(long id)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
SELECT ContactMessageId, SenderName, SenderEmail, SenderPhone, Subject, Message, IsRead, CreatedAt
FROM dbo.ContactMessages
WHERE ContactMessageId = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<bool> SetReadStatusAsync(long id, bool isRead)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"UPDATE dbo.ContactMessages SET IsRead=@IsRead WHERE ContactMessageId=@Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.Parameters.AddWithValue("@IsRead", isRead);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static ContactMessage Map(SqlDataReader r) => new()
    {
        ContactMessageId = r.GetInt64(r.GetOrdinal("ContactMessageId")),
        SenderName = r.GetString(r.GetOrdinal("SenderName")),
        SenderEmail = r.IsDBNull(r.GetOrdinal("SenderEmail")) ? null : r.GetString(r.GetOrdinal("SenderEmail")),
        SenderPhone = r.IsDBNull(r.GetOrdinal("SenderPhone")) ? null : r.GetString(r.GetOrdinal("SenderPhone")),
        Subject = r.IsDBNull(r.GetOrdinal("Subject")) ? null : r.GetString(r.GetOrdinal("Subject")),
        Message = r.GetString(r.GetOrdinal("Message")),
        IsRead = r.GetBoolean(r.GetOrdinal("IsRead")),
        CreatedAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
    };
}
