using MediConnect.API.Data;
using MediConnect.API.ViewModels.Authorization;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authorization;

public class UserMenuPermissionRepository
{
    private readonly DbConnectionFactory _factory;
    public UserMenuPermissionRepository(DbConnectionFactory factory) => _factory = factory;

    public async Task<List<UserMenuPermissionVM>> GetAsync(int userId)
    {
        var rows = new List<UserMenuPermissionVM>();
        using var c = _factory.GetConnection(); await c.OpenAsync();
        using var cmd = new SqlCommand("SELECT UserId,MenuId,CanView,CanAdd,CanEdit,CanDelete,CanExport FROM dbo.UserMenuPermissions WHERE UserId=@u ORDER BY MenuId", c);
        cmd.Parameters.AddWithValue("@u", userId);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) rows.Add(new() { UserId=r.GetInt32(0), MenuId=r.GetInt32(1), CanView=r.GetBoolean(2), CanAdd=r.GetBoolean(3), CanEdit=r.GetBoolean(4), CanDelete=r.GetBoolean(5), CanExport=r.GetBoolean(6) });
        return rows;
    }

    public async Task ReplaceAsync(int userId, IReadOnlyCollection<UserMenuPermissionVM> permissions)
    {
        using var c = _factory.GetConnection(); await c.OpenAsync();
        using var tx = (SqlTransaction)await c.BeginTransactionAsync();
        try
        {
            using (var del = new SqlCommand("DELETE FROM dbo.UserMenuPermissions WHERE UserId=@u", c, tx)) { del.Parameters.AddWithValue("@u", userId); await del.ExecuteNonQueryAsync(); }
            foreach (var p in permissions.Where(x => x.CanView))
            {
                using var ins = new SqlCommand("INSERT INTO dbo.UserMenuPermissions(UserId,MenuId,CanView,CanAdd,CanEdit,CanDelete,CanExport) VALUES(@u,@m,@v,@a,@e,@d,@x)", c, tx);
                ins.Parameters.AddWithValue("@u", userId); ins.Parameters.AddWithValue("@m", p.MenuId); ins.Parameters.AddWithValue("@v", p.CanView); ins.Parameters.AddWithValue("@a", p.CanAdd); ins.Parameters.AddWithValue("@e", p.CanEdit); ins.Parameters.AddWithValue("@d", p.CanDelete); ins.Parameters.AddWithValue("@x", p.CanExport); await ins.ExecuteNonQueryAsync();
            }
            await tx.CommitAsync();
        }
        catch { await tx.RollbackAsync(); throw; }
    }
}
