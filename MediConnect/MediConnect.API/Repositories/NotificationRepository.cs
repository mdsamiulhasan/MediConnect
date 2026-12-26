using MediConnect.API.Data;
using MediConnect.API.Models;
using Microsoft.Data.SqlClient;
using System.Data;
namespace MediConnect.API.Repositories;
public sealed class NotificationRepository
{
    private readonly DbConnectionFactory _factory;
    public NotificationRepository(DbConnectionFactory factory) => _factory=factory;
    public async Task<bool> IsActiveUserAsync(int userId)
    { using var cn=_factory.GetConnection(); await cn.OpenAsync(); using var cmd=new SqlCommand("SELECT CASE WHEN EXISTS(SELECT 1 FROM dbo.AppUsers WHERE UserId=@UserId AND IsActive=1 AND IsDeleted=0) THEN 1 ELSE 0 END",cn); cmd.Parameters.Add("@UserId",SqlDbType.Int).Value=userId; return Convert.ToInt32(await cmd.ExecuteScalarAsync())==1; }
    public async Task<(List<NotificationItem> Items, long Unread, long Total)> GetAsync(int userId, int page, int size)
    {
        var list=new List<NotificationItem>(); using var cn=_factory.GetConnection(); await cn.OpenAsync();
        using var cmd=new SqlCommand(@"SELECT COUNT_BIG(*) Total, COALESCE(SUM(CASE WHEN ReadAt IS NULL THEN CONVERT(BIGINT,1) ELSE 0 END),0) Unread FROM dbo.Notifications WHERE UserId=@UserId;
SELECT NotificationId,NotificationType,Title,Message,RelatedEntityType,RelatedEntityId,CreatedAt,ReadAt FROM dbo.Notifications WHERE UserId=@UserId ORDER BY CreatedAt DESC,NotificationId DESC OFFSET @Offset ROWS FETCH NEXT @Size ROWS ONLY;",cn);
        cmd.Parameters.Add("@UserId",SqlDbType.Int).Value=userId; cmd.Parameters.Add("@Offset",SqlDbType.Int).Value=(page-1)*size; cmd.Parameters.Add("@Size",SqlDbType.Int).Value=size;
        using var r=await cmd.ExecuteReaderAsync(); await r.ReadAsync(); var total=r.GetInt64(0); var unread=r.GetInt64(1); await r.NextResultAsync();
        while(await r.ReadAsync()) list.Add(new NotificationItem { NotificationId=r.GetInt64(0),NotificationType=r.GetString(1),Title=r.GetString(2),Message=r.GetString(3),RelatedEntityType=r.IsDBNull(4)?null:r.GetString(4),RelatedEntityId=r.IsDBNull(5)?null:r.GetInt64(5),CreatedAt=r.GetDateTime(6),ReadAt=r.IsDBNull(7)?null:r.GetDateTime(7) });
        return(list,unread,total);
    }
    public async Task<bool> InsertEventIfAbsentAsync(int userId,string type,string title,string message,string? entityType,long? entityId,string eventKey)
    {
        using var cn=_factory.GetConnection(); await cn.OpenAsync();
        using var cmd=new SqlCommand(@"IF NOT EXISTS(SELECT 1 FROM dbo.Notifications WHERE EventKey=@EventKey)
BEGIN INSERT dbo.Notifications(UserId,NotificationType,Title,Message,RelatedEntityType,RelatedEntityId,EventKey)
VALUES(@UserId,@Type,@Title,@Message,@EntityType,@EntityId,@EventKey); SELECT 1; END ELSE SELECT 0;",cn);
        cmd.Parameters.Add("@UserId",SqlDbType.Int).Value=userId; cmd.Parameters.Add("@Type",SqlDbType.NVarChar,50).Value=type;
        cmd.Parameters.Add("@Title",SqlDbType.NVarChar,200).Value=title; cmd.Parameters.Add("@Message",SqlDbType.NVarChar,1000).Value=message;
        cmd.Parameters.Add("@EntityType",SqlDbType.NVarChar,50).Value=(object?)entityType??DBNull.Value;
        cmd.Parameters.Add("@EntityId",SqlDbType.BigInt).Value=(object?)entityId??DBNull.Value;
        cmd.Parameters.Add("@EventKey",SqlDbType.NVarChar,200).Value=eventKey;
        try { return Convert.ToInt32(await cmd.ExecuteScalarAsync())==1; }
        catch(SqlException ex) when(ex.Number is 2601 or 2627) { return false; }
    }
    public async Task<long> GetUnreadCountAsync(int userId)
    {
        using var cn = _factory.GetConnection();
        await cn.OpenAsync();
        using var cmd = new SqlCommand("SELECT COUNT_BIG(*) FROM dbo.Notifications WHERE UserId=@UserId AND ReadAt IS NULL", cn);
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        var result = await cmd.ExecuteScalarAsync();
        return result is null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
    }

    public async Task<(int? DoctorUserId,int? PatientUserId)> GetAppointmentRecipientsAsync(long appointmentId)
    {
        using var cn=_factory.GetConnection(); await cn.OpenAsync();
        using var cmd=new SqlCommand(@"SELECT CASE WHEN du.IsActive=1 AND du.IsDeleted=0 THEN d.UserId END,
CASE WHEN pu.IsActive=1 AND pu.IsDeleted=0 THEN p.UserId END FROM dbo.Appointments a
INNER JOIN dbo.DoctorProfiles d ON d.DoctorId=a.DoctorId
INNER JOIN dbo.Patients p ON p.PatientId=a.PatientId
LEFT JOIN dbo.AppUsers du ON du.UserId=d.UserId LEFT JOIN dbo.AppUsers pu ON pu.UserId=p.UserId
WHERE a.AppointmentId=@Id",cn);
        cmd.Parameters.Add("@Id",SqlDbType.BigInt).Value=appointmentId; using var r=await cmd.ExecuteReaderAsync();
        if(!await r.ReadAsync())return(null,null); return(r.IsDBNull(0)?null:r.GetInt32(0),r.IsDBNull(1)?null:r.GetInt32(1));
    }
    public async Task<List<int>> GetSuperAdminRecipientsAsync()
    {
        var users=new List<int>(); using var cn=_factory.GetConnection(); await cn.OpenAsync();
        using var cmd=new SqlCommand(@"SELECT DISTINCT u.UserId FROM dbo.AppUsers u JOIN dbo.UserRoles ur ON ur.UserId=u.UserId
JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE u.IsActive=1 AND u.IsDeleted=0 AND r.IsActive=1 AND r.NormalizedRoleName=N'SUPERADMIN'",cn);
        using var r=await cmd.ExecuteReaderAsync(); while(await r.ReadAsync())users.Add(r.GetInt32(0)); return users;
    }
    public async Task<List<int>> GetSelectedContentRecipientsAsync(long contentId)
    {
        var users=new List<int>(); using var cn=_factory.GetConnection(); await cn.OpenAsync();
        using var cmd=new SqlCommand(@"SELECT DISTINCT x.UserId FROM dbo.Contents c JOIN (
 SELECT cau.UserId FROM dbo.ContentAccessUsers cau WHERE cau.ContentId=@Id AND cau.CanView=1
 UNION SELECT ur.UserId FROM dbo.ContentAccessRoles car JOIN dbo.UserRoles ur ON ur.RoleId=car.RoleId
 JOIN dbo.Roles r ON r.RoleId=ur.RoleId AND r.IsActive=1 WHERE car.ContentId=@Id AND car.CanView=1
) x ON 1=1 JOIN dbo.AppUsers u ON u.UserId=x.UserId AND u.IsActive=1 AND u.IsDeleted=0
WHERE c.ContentId=@Id AND c.IsDeleted=0 AND c.ContentStatus=N'Published' AND c.Visibility IN (N'SelectedUser',N'SelectedRole')",cn);
        cmd.Parameters.Add("@Id",SqlDbType.BigInt).Value=contentId; using var r=await cmd.ExecuteReaderAsync(); while(await r.ReadAsync())users.Add(r.GetInt32(0)); return users;
    }
    public async Task<List<int>> GetActiveUsersInRolesAsync(IEnumerable<int> roleIds)
    {
        var roles=roleIds.Distinct().ToArray(); if(roles.Length==0)return new();
        using var cn=_factory.GetConnection(); await cn.OpenAsync();
        var names=roles.Select((_,i)=>"@Role"+i).ToArray();
        using var cmd=new SqlCommand($@"SELECT DISTINCT u.UserId FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId AND r.IsActive=1
JOIN dbo.AppUsers u ON u.UserId=ur.UserId AND u.IsActive=1 AND u.IsDeleted=0 WHERE ur.RoleId IN ({string.Join(",",names)})",cn);
        for(var i=0;i<roles.Length;i++)cmd.Parameters.Add(names[i],SqlDbType.Int).Value=roles[i];
        var result=new List<int>(); using var reader=await cmd.ExecuteReaderAsync(); while(await reader.ReadAsync())result.Add(reader.GetInt32(0)); return result;
    }
    public async Task<bool> MarkReadAsync(long id,int userId)
    { using var cn=_factory.GetConnection(); await cn.OpenAsync(); using var cmd=new SqlCommand("UPDATE dbo.Notifications SET ReadAt=COALESCE(ReadAt,SYSUTCDATETIME()) WHERE NotificationId=@Id AND UserId=@UserId",cn); cmd.Parameters.Add("@Id",SqlDbType.BigInt).Value=id; cmd.Parameters.Add("@UserId",SqlDbType.Int).Value=userId; return await cmd.ExecuteNonQueryAsync()>0; }
    public async Task<int> MarkAllReadAsync(int userId)
    { using var cn=_factory.GetConnection(); await cn.OpenAsync(); using var cmd=new SqlCommand("UPDATE dbo.Notifications SET ReadAt=SYSUTCDATETIME() WHERE UserId=@UserId AND ReadAt IS NULL",cn); cmd.Parameters.Add("@UserId",SqlDbType.Int).Value=userId; return await cmd.ExecuteNonQueryAsync(); }
    public async Task<bool> DeleteAsync(long id,int userId)
    { using var cn=_factory.GetConnection(); await cn.OpenAsync(); using var cmd=new SqlCommand("DELETE dbo.Notifications WHERE NotificationId=@Id AND UserId=@UserId",cn); cmd.Parameters.Add("@Id",SqlDbType.BigInt).Value=id; cmd.Parameters.Add("@UserId",SqlDbType.Int).Value=userId; return await cmd.ExecuteNonQueryAsync()>0; }
}
