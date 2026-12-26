namespace MediConnect.UI.Models.Dashboard;

public sealed class DashboardOverviewVM
{
    public DateTime GeneratedAtUtc { get; set; }
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public DashboardUserStatistics Users { get; set; } = new();
    public DashboardDoctorStatistics Doctors { get; set; } = new();
    public DashboardPatientStatistics Patients { get; set; } = new();
    public DashboardAppointmentStatistics Appointments { get; set; } = new();
    public DashboardContentStatistics Contents { get; set; } = new();
    public List<DashboardChartValueVM> AppointmentOverview { get; set; } = new();
    public List<DashboardMonthValueVM> MonthlyAppointments { get; set; } = new();
    public List<DashboardChartValueVM> UserDistribution { get; set; } = new();
    public List<DashboardChartValueVM> ContentDistribution { get; set; } = new();
    public List<DashboardActivityVM> RecentActivities { get; set; } = new();
}

public sealed class DashboardPageVM
{
    public DashboardOverviewVM? Overview { get; set; }
    public string Period { get; set; } = "thisYear";
    public string? ErrorMessage { get; set; }
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
}

public sealed class DashboardUserStatistics
{
    public long TotalUsers { get; set; }
    public long ActiveUsers { get; set; }
    public long InactiveUsers { get; set; }
    public long TotalDoctors { get; set; }
    public long TotalPatients { get; set; }
    public long TotalSuperAdmins { get; set; }
}

public sealed class DashboardDoctorStatistics
{
    public long TotalDoctorProfiles { get; set; }
    public long ActiveDoctors { get; set; }
    public long InactiveDoctors { get; set; }
    public long DoctorsWithProfiles { get; set; }
    public long DoctorsWithoutProfiles { get; set; }
}

public sealed class DashboardPatientStatistics
{
    public long TotalPatients { get; set; }
    public long ActivePatients { get; set; }
    public long InactivePatients { get; set; }
    public long RecentlyRegisteredPatients { get; set; }
}

public sealed class DashboardAppointmentStatistics
{
    public long TotalAppointments { get; set; }
    public long PendingAppointments { get; set; }
    public long ConfirmedAppointments { get; set; }
    public long CompletedAppointments { get; set; }
    public long CancelledAppointments { get; set; }
    public long NoShowAppointments { get; set; }
    public long RescheduledAppointments { get; set; }
    public long TodaysAppointments { get; set; }
    public long UpcomingAppointments { get; set; }
    public long PendingAppointmentRequests { get; set; }
    public long TotalAppointmentRequests { get; set; }
}

public sealed class DashboardContentStatistics
{
    public long TotalContents { get; set; }
    public long PublishedContents { get; set; }
    public long DraftContents { get; set; }
    public long PendingContents { get; set; }
    public long ArchivedContents { get; set; }
    public long TotalContentFiles { get; set; }
    public long TotalContentCategories { get; set; }
}

public sealed class DashboardChartValueVM
{
    public string Label { get; set; } = string.Empty;
    public long Value { get; set; }
}

public sealed class DashboardMonthValueVM
{
    public string Label { get; set; } = string.Empty;
    public long Value { get; set; }
}

public sealed class DashboardActivityVM
{
    public string ActivityType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
}
