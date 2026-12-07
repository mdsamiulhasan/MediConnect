using MediConnect.API.Data;
using MediConnect.API.ViewModels.Reports;
using Microsoft.Data.SqlClient;
using System.Data;
namespace MediConnect.API.Repositories;

public sealed class DetailedReportsRepository
{
    private readonly DbConnectionFactory _factory;
    public DetailedReportsRepository(DbConnectionFactory factory) => _factory = factory;

    public async Task<DetailedReportsVM> GetAsync(DateOnly from, DateOnly to, int page, int pageSize)
    {
        var model = new DetailedReportsVM { DateFrom=from, DateTo=to, Page=page, PageSize=pageSize };
        using var cn=_factory.GetConnection(); await cn.OpenAsync();
        using var cmd=new SqlCommand(@"
;WITH G AS (
 SELECT d.DoctorId,d.FullName,COUNT_BIG(*) Total,
 SUM(CASE WHEN a.AppointmentStatus=N'Pending' THEN CONVERT(BIGINT,1) ELSE 0 END) Pending,
 SUM(CASE WHEN a.AppointmentStatus=N'Confirmed' THEN CONVERT(BIGINT,1) ELSE 0 END) Confirmed,
 SUM(CASE WHEN a.AppointmentStatus=N'Completed' THEN CONVERT(BIGINT,1) ELSE 0 END) Completed,
 SUM(CASE WHEN a.AppointmentStatus=N'Cancelled' THEN CONVERT(BIGINT,1) ELSE 0 END) Cancelled,
 SUM(CASE WHEN a.AppointmentStatus=N'NoShow' THEN CONVERT(BIGINT,1) ELSE 0 END) NoShow,
 SUM(CASE WHEN a.AppointmentStatus=N'Rescheduled' THEN CONVERT(BIGINT,1) ELSE 0 END) Rescheduled
 FROM dbo.Appointments a INNER JOIN dbo.DoctorProfiles d ON d.DoctorId=a.DoctorId
 WHERE a.AppointmentDate>=@From AND a.AppointmentDate<@ToExclusive GROUP BY d.DoctorId,d.FullName)
SELECT DoctorId,FullName,Total,Pending,Confirmed,Completed,Cancelled,NoShow,Rescheduled FROM G ORDER BY Total DESC,FullName OFFSET @Offset ROWS FETCH NEXT @Size ROWS ONLY;
SELECT COALESCE(NULLIF(LTRIM(RTRIM(PrimarySpecialty)),N''),N'Unspecified') Label,COUNT_BIG(*) Total FROM dbo.DoctorProfiles WHERE IsActive=1 GROUP BY COALESCE(NULLIF(LTRIM(RTRIM(PrimarySpecialty)),N''),N'Unspecified') ORDER BY Total DESC,Label OFFSET @Offset ROWS FETCH NEXT @Size ROWS ONLY;
SELECT CONVERT(DATE,CreatedAt) ReportDate,COUNT_BIG(*) Total FROM dbo.Patients WHERE CreatedAt>=@From AND CreatedAt<@ToExclusive GROUP BY CONVERT(DATE,CreatedAt) ORDER BY ReportDate OFFSET @Offset ROWS FETCH NEXT @Size ROWS ONLY;
SELECT AppointmentDate,AppointmentStatus,COUNT_BIG(*) Total FROM dbo.Appointments WHERE AppointmentDate>=@From AND AppointmentDate<@ToExclusive GROUP BY AppointmentDate,AppointmentStatus ORDER BY AppointmentDate,AppointmentStatus OFFSET @Offset ROWS FETCH NEXT @Size ROWS ONLY;
SELECT d.DoctorId,d.FullName,COUNT_BIG(c.ContentId) Total,
 SUM(CASE WHEN c.ContentStatus=N'Published' THEN CONVERT(BIGINT,1) ELSE 0 END) Published,
 SUM(CASE WHEN c.ContentStatus=N'Draft' THEN CONVERT(BIGINT,1) ELSE 0 END) Draft,
 SUM(CASE WHEN c.ContentStatus=N'Pending' THEN CONVERT(BIGINT,1) ELSE 0 END) Pending,
 SUM(CASE WHEN c.ContentStatus=N'Archived' THEN CONVERT(BIGINT,1) ELSE 0 END) Archived
 FROM dbo.DoctorProfiles d LEFT JOIN dbo.Contents c ON c.DoctorId=d.DoctorId AND c.IsDeleted=0 AND c.CreatedAt>=@From AND c.CreatedAt<@ToExclusive
 GROUP BY d.DoctorId,d.FullName ORDER BY Total DESC,d.FullName OFFSET @Offset ROWS FETCH NEXT @Size ROWS ONLY;
SELECT ContentType Label,COUNT_BIG(*) Total FROM dbo.Contents WHERE IsDeleted=0 AND CreatedAt>=@From AND CreatedAt<@ToExclusive GROUP BY ContentType ORDER BY Total DESC,ContentType OFFSET @Offset ROWS FETCH NEXT @Size ROWS ONLY;",cn);
        cmd.Parameters.Add("@From",SqlDbType.Date).Value=from.ToDateTime(TimeOnly.MinValue);
        cmd.Parameters.Add("@ToExclusive",SqlDbType.Date).Value=to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        cmd.Parameters.Add("@Offset",SqlDbType.Int).Value=(page-1)*pageSize;
        cmd.Parameters.Add("@Size",SqlDbType.Int).Value=pageSize;
        using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync()) model.DoctorAppointments.Add(new(){DoctorId=r.GetInt32(0),DoctorName=r.GetString(1),Total=r.GetInt64(2),Pending=r.GetInt64(3),Confirmed=r.GetInt64(4),Completed=r.GetInt64(5),Cancelled=r.GetInt64(6),NoShow=r.GetInt64(7),Rescheduled=r.GetInt64(8)});
        await r.NextResultAsync(); while(await r.ReadAsync()) model.Specializations.Add(new(){Specialization=r.GetString(0),DoctorCount=r.GetInt64(1)});
        await r.NextResultAsync(); while(await r.ReadAsync()) model.PatientRegistrations.Add(new(){Date=DateOnly.FromDateTime(r.GetDateTime(0)),Registrations=r.GetInt64(1)});
        await r.NextResultAsync(); while(await r.ReadAsync()) model.DailyAppointments.Add(new(){Date=DateOnly.FromDateTime(r.GetDateTime(0)),Status=r.GetString(1),Total=r.GetInt64(2)});
        await r.NextResultAsync(); while(await r.ReadAsync()) model.DoctorContents.Add(new(){DoctorId=r.GetInt32(0),DoctorName=r.GetString(1),Total=r.GetInt64(2),Published=r.GetInt64(3),Draft=r.GetInt64(4),Pending=r.GetInt64(5),Archived=r.GetInt64(6)});
        await r.NextResultAsync(); while(await r.ReadAsync()) model.ContentTypes.Add(new(){Label=r.GetString(0),Total=r.GetInt64(1)});
        return model;
    }
}
