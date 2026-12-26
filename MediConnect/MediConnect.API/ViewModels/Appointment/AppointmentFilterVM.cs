namespace MediConnect.API.ViewModels.Appointment;

/// <summary>
/// Internal query/filter model passed from the service to the repository.
/// All constraints are applied in SQL through parameterized ADO.NET queries.
/// </summary>
public class AppointmentFilterVM
{
    public string? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDateExclusive { get; set; }
    public string? Search { get; set; }
    public string SortBy { get; set; } = "date";
    public string SortDir { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; }

    // Optional ownership constraints used by the my-appointments query.
    public long? PatientId { get; set; }
    public int? DoctorId { get; set; }
}
