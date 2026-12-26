using MediConnect.API.Data;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Public;

public class PublicInquiryRepository
{
    private readonly DbConnectionFactory _factory;
    public PublicInquiryRepository(DbConnectionFactory factory) { _factory = factory; }

    public async Task<long> CreateContactMessageAsync(string name, string? email, string? phone, string? subject, string message)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var cmd = new SqlCommand(@"
INSERT INTO dbo.ContactMessages (SenderName, SenderEmail, SenderPhone, Subject, Message, IsRead, CreatedAt)
OUTPUT INSERTED.ContactMessageId
VALUES (@Name, @Email, @Phone, @Subject, @Message, 0, SYSUTCDATETIME())", conn);
        cmd.Parameters.AddWithValue("@Name", name);
        cmd.Parameters.AddWithValue("@Email", (object?)email ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Phone", (object?)phone ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Subject", (object?)subject ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Message", message);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }
}
