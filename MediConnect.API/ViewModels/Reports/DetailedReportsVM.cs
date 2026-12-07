namespace MediConnect.API.ViewModels.Reports;

public sealed class DetailedReportsVM
{
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<DoctorAppointmentReportVM> DoctorAppointments { get; set; } = new();
    public List<SpecializationReportVM> Specializations { get; set; } = new();
    public List<PatientRegistrationTrendVM> PatientRegistrations { get; set; } = new();
    public List<DailyAppointmentReportVM> DailyAppointments { get; set; } = new();
    public List<DoctorContentReportVM> DoctorContents { get; set; } = new();
    public List<DistributionReportVM> ContentTypes { get; set; } = new();
    public long DoctorAppointmentsTotal { get; set; }
    public long SpecializationsTotal { get; set; }
    public long PatientRegistrationsTotal { get; set; }
    public long DailyAppointmentsTotal { get; set; }
    public long DoctorContentsTotal { get; set; }
    public long ContentTypesTotal { get; set; }
}
public sealed class DoctorAppointmentReportVM { public int DoctorId { get; set; } public string DoctorName { get; set; } = ""; public long Total { get; set; } public long Pending { get; set; } public long Confirmed { get; set; } public long Completed { get; set; } public long Cancelled { get; set; } public long NoShow { get; set; } public long Rescheduled { get; set; } }
public sealed class SpecializationReportVM { public string Specialization { get; set; } = ""; public long DoctorCount { get; set; } }
public sealed class PatientRegistrationTrendVM { public DateOnly Date { get; set; } public long Registrations { get; set; } }
public sealed class DailyAppointmentReportVM { public DateOnly Date { get; set; } public string Status { get; set; } = ""; public long Total { get; set; } }
public sealed class DoctorContentReportVM { public int DoctorId { get; set; } public string DoctorName { get; set; } = ""; public long Total { get; set; } public long Published { get; set; } public long Draft { get; set; } public long Pending { get; set; } public long Archived { get; set; } }
public sealed class DistributionReportVM { public string Label { get; set; } = ""; public long Total { get; set; } }
