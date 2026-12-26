using System.Data;
using MediConnect.API.Data;
using MediConnect.API.ViewModels.Dashboard;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Dashboard;

public sealed class DashboardRepository
{
    private const string OverviewSql = @"
SET NOCOUNT ON;

;WITH UserRoleFlags AS
(
    SELECT u.UserId, u.IsActive,
        MAX(CASE WHEN r.NormalizedRoleName = N'SUPERADMIN' THEN 1 ELSE 0 END) AS HasSuperAdminRole,
        MAX(CASE WHEN r.NormalizedRoleName = N'DOCTOR' THEN 1 ELSE 0 END) AS HasDoctorRole,
        MAX(CASE WHEN r.NormalizedRoleName = N'PATIENT' THEN 1 ELSE 0 END) AS HasPatientRole
    FROM dbo.AppUsers u
    LEFT JOIN dbo.UserRoles ur ON ur.UserId = u.UserId
    LEFT JOIN dbo.Roles r ON r.RoleId = ur.RoleId AND r.IsActive = 1
    WHERE u.IsDeleted = 0
    GROUP BY u.UserId, u.IsActive
)
SELECT
    COUNT_BIG(*) AS TotalUsers,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN IsActive = 1 THEN 1 ELSE 0 END)), 0) AS ActiveUsers,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN IsActive = 0 THEN 1 ELSE 0 END)), 0) AS InactiveUsers,
    COALESCE(SUM(CONVERT(BIGINT, HasDoctorRole)), 0) AS TotalDoctors,
    COALESCE(SUM(CONVERT(BIGINT, HasPatientRole)), 0) AS TotalPatients,
    COALESCE(SUM(CONVERT(BIGINT, HasSuperAdminRole)), 0) AS TotalSuperAdmins,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN HasSuperAdminRole = 1 THEN 1 ELSE 0 END)), 0) AS SuperAdminDistribution,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN HasSuperAdminRole = 0 AND HasDoctorRole = 1 THEN 1 ELSE 0 END)), 0) AS DoctorDistribution,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN HasSuperAdminRole = 0 AND HasDoctorRole = 0 AND HasPatientRole = 1 THEN 1 ELSE 0 END)), 0) AS PatientDistribution,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN HasSuperAdminRole = 0 AND HasDoctorRole = 0 AND HasPatientRole = 0 THEN 1 ELSE 0 END)), 0) AS OtherDistribution
FROM UserRoleFlags;

SELECT
    (SELECT COUNT_BIG(*) FROM dbo.DoctorProfiles) AS TotalDoctorProfiles,
    (SELECT COUNT_BIG(*) FROM dbo.DoctorProfiles WHERE IsActive = 1) AS ActiveDoctors,
    (SELECT COUNT_BIG(*) FROM dbo.DoctorProfiles WHERE IsActive = 0) AS InactiveDoctors,
    (SELECT COUNT_BIG(*) FROM dbo.AppUsers u
        WHERE u.IsDeleted = 0 AND EXISTS
        (SELECT 1 FROM dbo.UserRoles ur INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId AND r.IsActive = 1
         WHERE ur.UserId = u.UserId AND r.NormalizedRoleName = N'DOCTOR')
        AND EXISTS (SELECT 1 FROM dbo.DoctorProfiles d WHERE d.UserId = u.UserId)) AS DoctorsWithProfiles,
    (SELECT COUNT_BIG(*) FROM dbo.AppUsers u
        WHERE u.IsDeleted = 0 AND EXISTS
        (SELECT 1 FROM dbo.UserRoles ur INNER JOIN dbo.Roles r ON r.RoleId = ur.RoleId AND r.IsActive = 1
         WHERE ur.UserId = u.UserId AND r.NormalizedRoleName = N'DOCTOR')
        AND NOT EXISTS (SELECT 1 FROM dbo.DoctorProfiles d WHERE d.UserId = u.UserId)) AS DoctorsWithoutProfiles,
    (SELECT COUNT_BIG(*) FROM dbo.Patients) AS TotalPatients,
    (SELECT COUNT_BIG(*) FROM dbo.Patients WHERE IsActive = 1) AS ActivePatients,
    (SELECT COUNT_BIG(*) FROM dbo.Patients WHERE IsActive = 0) AS InactivePatients,
    (SELECT COUNT_BIG(*) FROM dbo.Patients WHERE CreatedAt >= DATEADD(DAY, -30, SYSUTCDATETIME())) AS RecentlyRegisteredPatients;

SELECT
    COUNT_BIG(*) AS TotalAppointments,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN AppointmentStatus = N'Pending' THEN 1 ELSE 0 END)), 0) AS PendingAppointments,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN AppointmentStatus = N'Confirmed' THEN 1 ELSE 0 END)), 0) AS ConfirmedAppointments,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN AppointmentStatus = N'Completed' THEN 1 ELSE 0 END)), 0) AS CompletedAppointments,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN AppointmentStatus = N'Cancelled' THEN 1 ELSE 0 END)), 0) AS CancelledAppointments,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN AppointmentStatus = N'NoShow' THEN 1 ELSE 0 END)), 0) AS NoShowAppointments,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN AppointmentStatus = N'Rescheduled' THEN 1 ELSE 0 END)), 0) AS RescheduledAppointments,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN AppointmentDate = CONVERT(DATE, GETDATE()) THEN 1 ELSE 0 END)), 0) AS TodaysAppointments,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN AppointmentDate > CONVERT(DATE, GETDATE())
        AND AppointmentStatus IN (N'Pending', N'Confirmed', N'Rescheduled') THEN 1 ELSE 0 END)), 0) AS UpcomingAppointments
FROM dbo.Appointments;

SELECT
    COUNT_BIG(*) AS TotalAppointmentRequests,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN Status = N'Pending' THEN 1 ELSE 0 END)), 0) AS PendingAppointmentRequests
FROM dbo.AppointmentRequests;

SELECT DATEFROMPARTS(YEAR(AppointmentDate), MONTH(AppointmentDate), 1) AS MonthStart,
    AppointmentStatus AS Label, COUNT_BIG(*) AS Value
FROM dbo.Appointments
WHERE AppointmentDate >= @FromDate AND AppointmentDate < @ToDateExclusive
GROUP BY DATEFROMPARTS(YEAR(AppointmentDate), MONTH(AppointmentDate), 1), AppointmentStatus
ORDER BY MonthStart, CASE AppointmentStatus
    WHEN N'Pending' THEN 1 WHEN N'Confirmed' THEN 2 WHEN N'Completed' THEN 3
    WHEN N'Cancelled' THEN 4 WHEN N'NoShow' THEN 5 WHEN N'Rescheduled' THEN 6 ELSE 7 END;

SELECT
    (SELECT COUNT_BIG(*) FROM dbo.ContentFiles f INNER JOIN dbo.Contents c ON c.ContentId = f.ContentId
     WHERE f.IsDeleted = 0 AND c.IsDeleted = 0) AS TotalContentFiles,
    (SELECT COUNT_BIG(*) FROM dbo.ContentCategories WHERE IsActive = 1) AS TotalContentCategories;

SELECT ContentStatus AS Label, COUNT_BIG(*) AS Value
FROM dbo.Contents
WHERE IsDeleted = 0
GROUP BY ContentStatus
ORDER BY CASE ContentStatus WHEN N'Published' THEN 1 WHEN N'Draft' THEN 2
    WHEN N'Pending' THEN 3 WHEN N'Archived' THEN 4 ELSE 5 END;

;WITH ActivityRows AS
(
    SELECT N'Registration' AS ActivityType,
        N'New account registered (account #' + CONVERT(NVARCHAR(20), u.UserId) + N')' AS Description,
        u.CreatedAt AS OccurredAt
    FROM dbo.AppUsers u
    WHERE u.IsDeleted = 0 AND u.CreatedAt >= @FromDateTime AND u.CreatedAt < @ToDateTime

    UNION ALL
    SELECT N'Successful login',
        N'Successful sign-in (account #' + CONVERT(NVARCHAR(20), lh.UserId) + N')', lh.LoginAt
    FROM dbo.LoginHistories lh
    WHERE lh.IsSuccessful = 1 AND lh.UserId IS NOT NULL
      AND lh.LoginAt >= @FromDateTime AND lh.LoginAt < @ToDateTime

    UNION ALL
    SELECT N'Appointment', N'Appointment booked (appointment ' + a.AppointmentNo + N')', a.CreatedAt
    FROM dbo.Appointments a
    WHERE a.CreatedAt >= @FromDateTime AND a.CreatedAt < @ToDateTime

    UNION ALL
    SELECT N'Content publication', N'Published content: ' + c.Title, c.PublishedAt
    FROM dbo.Contents c
    WHERE c.IsDeleted = 0 AND c.ContentStatus = N'Published' AND c.PublishedAt IS NOT NULL
      AND c.PublishedAt >= @FromDateTime AND c.PublishedAt < @ToDateTime
)
SELECT TOP (15) ActivityType, Description, OccurredAt
FROM ActivityRows
ORDER BY OccurredAt DESC;
";

    private readonly DbConnectionFactory _connectionFactory;

    public DashboardRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<DashboardOverviewVM> GetOverviewAsync(DateOnly fromDate, DateOnly toDate)
    {
        var model = new DashboardOverviewVM { DateFrom = fromDate, DateTo = toDate };

        // DATE columns (e.g. AppointmentDate) use local calendar dates.
        var fromDateValue = fromDate.ToDateTime(TimeOnly.MinValue);
        var toDateExclusive = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // Timestamp columns (AppUsers.CreatedAt, LoginHistories.LoginAt,
        // Appointments.CreatedAt, Contents.PublishedAt) are written in UTC, so the
        // selected local calendar range must be converted to UTC before comparing.
        var fromUtc = DateTime.SpecifyKind(fromDateValue, DateTimeKind.Local).ToUniversalTime();
        var toUtcExclusive = DateTime.SpecifyKind(toDateExclusive, DateTimeKind.Local).ToUniversalTime();

        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();
        using var command = new SqlCommand(OverviewSql, connection);
        command.Parameters.Add("@FromDate", SqlDbType.Date).Value = fromDateValue;
        command.Parameters.Add("@ToDateExclusive", SqlDbType.Date).Value = toDateExclusive;
        command.Parameters.Add("@FromDateTime", SqlDbType.DateTime2).Value = fromUtc;
        command.Parameters.Add("@ToDateTime", SqlDbType.DateTime2).Value = toUtcExclusive;

        using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess);
        if (await reader.ReadAsync())
        {
            model.Users = new DashboardUserStatistics
            {
                TotalUsers = GetLong(reader, "TotalUsers"),
                ActiveUsers = GetLong(reader, "ActiveUsers"),
                InactiveUsers = GetLong(reader, "InactiveUsers"),
                TotalDoctors = GetLong(reader, "TotalDoctors"),
                TotalPatients = GetLong(reader, "TotalPatients"),
                TotalSuperAdmins = GetLong(reader, "TotalSuperAdmins")
            };
            model.UserDistribution = new()
            {
                new() { Label = "Super Admins", Value = GetLong(reader, "SuperAdminDistribution") },
                new() { Label = "Doctors", Value = GetLong(reader, "DoctorDistribution") },
                new() { Label = "Patients", Value = GetLong(reader, "PatientDistribution") },
                new() { Label = "Other users", Value = GetLong(reader, "OtherDistribution") }
            };
        }

        if (await reader.NextResultAsync() && await reader.ReadAsync())
        {
            model.Doctors = new DashboardDoctorStatistics
            {
                TotalDoctorProfiles = GetLong(reader, "TotalDoctorProfiles"),
                ActiveDoctors = GetLong(reader, "ActiveDoctors"),
                InactiveDoctors = GetLong(reader, "InactiveDoctors"),
                DoctorsWithProfiles = GetLong(reader, "DoctorsWithProfiles"),
                DoctorsWithoutProfiles = GetLong(reader, "DoctorsWithoutProfiles")
            };
            model.Patients = new DashboardPatientStatistics
            {
                TotalPatients = GetLong(reader, "TotalPatients"),
                ActivePatients = GetLong(reader, "ActivePatients"),
                InactivePatients = GetLong(reader, "InactivePatients"),
                RecentlyRegisteredPatients = GetLong(reader, "RecentlyRegisteredPatients")
            };
        }

        if (await reader.NextResultAsync() && await reader.ReadAsync())
        {
            model.Appointments = new DashboardAppointmentStatistics
            {
                TotalAppointments = GetLong(reader, "TotalAppointments"),
                PendingAppointments = GetLong(reader, "PendingAppointments"),
                ConfirmedAppointments = GetLong(reader, "ConfirmedAppointments"),
                CompletedAppointments = GetLong(reader, "CompletedAppointments"),
                CancelledAppointments = GetLong(reader, "CancelledAppointments"),
                NoShowAppointments = GetLong(reader, "NoShowAppointments"),
                RescheduledAppointments = GetLong(reader, "RescheduledAppointments"),
                TodaysAppointments = GetLong(reader, "TodaysAppointments"),
                UpcomingAppointments = GetLong(reader, "UpcomingAppointments")
            };
        }

        if (await reader.NextResultAsync() && await reader.ReadAsync())
        {
            model.Appointments.TotalAppointmentRequests = GetLong(reader, "TotalAppointmentRequests");
            model.Appointments.PendingAppointmentRequests = GetLong(reader, "PendingAppointmentRequests");
        }

        if (await reader.NextResultAsync())
        {
            var statusCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var monthlyCounts = new Dictionary<DateOnly, long>();
            while (await reader.ReadAsync())
            {
                var month = DateOnly.FromDateTime(reader.GetDateTime(0));
                var status = reader.GetString(1);
                var value = reader.GetInt64(2);
                statusCounts[status] = statusCounts.GetValueOrDefault(status) + value;
                monthlyCounts[month] = monthlyCounts.GetValueOrDefault(month) + value;
            }

            foreach (var status in new[] { "Pending", "Confirmed", "Completed", "Cancelled", "NoShow", "Rescheduled" })
            {
                var label = status == "NoShow" ? "No-show" : status;
                model.AppointmentOverview.Add(new DashboardChartValueVM { Label = label, Value = statusCounts.GetValueOrDefault(status) });
            }
            var cursor = new DateOnly(fromDate.Year, fromDate.Month, 1);
            var lastMonth = new DateOnly(toDate.Year, toDate.Month, 1);
            while (cursor <= lastMonth)
            {
                model.MonthlyAppointments.Add(new DashboardMonthValueVM
                {
                    Label = cursor.ToString("MMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    Value = monthlyCounts.GetValueOrDefault(cursor)
                });
                cursor = cursor.AddMonths(1);
            }
        }

        if (await reader.NextResultAsync())
        {
            if (await reader.ReadAsync())
            {
                model.Contents = new DashboardContentStatistics
                {
                    TotalContentFiles = GetLong(reader, "TotalContentFiles"),
                    TotalContentCategories = GetLong(reader, "TotalContentCategories")
                };
            }
        }

        if (await reader.NextResultAsync())
        {
            var statusCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            while (await reader.ReadAsync())
                statusCounts[reader.GetString(0)] = reader.GetInt64(1);
            model.Contents.PublishedContents = statusCounts.GetValueOrDefault("Published");
            model.Contents.DraftContents = statusCounts.GetValueOrDefault("Draft");
            model.Contents.PendingContents = statusCounts.GetValueOrDefault("Pending");
            model.Contents.ArchivedContents = statusCounts.GetValueOrDefault("Archived");
            model.Contents.TotalContents = statusCounts.Values.Sum();
            foreach (var status in new[] { "Published", "Draft", "Pending", "Archived" })
                model.ContentDistribution.Add(new DashboardChartValueVM { Label = status, Value = statusCounts.GetValueOrDefault(status) });
        }

        if (await reader.NextResultAsync())
        {
            while (await reader.ReadAsync())
            {
                model.RecentActivities.Add(new DashboardActivityVM
                {
                    ActivityType = reader.GetString(0),
                    Description = reader.GetString(1),
                    // Stored in UTC; convert for display in the server's local time.
                    OccurredAt = DateTime.SpecifyKind(reader.GetDateTime(2), DateTimeKind.Utc).ToLocalTime()
                });
            }
        }

        model.GeneratedAtUtc = DateTime.UtcNow;
        return model;
    }

    private static long GetLong(SqlDataReader reader, string name)
    {
        var ordinal = reader.GetOrdinal(name);
        return reader.IsDBNull(ordinal) ? 0 : Convert.ToInt64(reader.GetValue(ordinal));
    }
}
