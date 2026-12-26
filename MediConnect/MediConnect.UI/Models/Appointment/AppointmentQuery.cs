namespace MediConnect.UI.Models.Appointment;

/// <summary>
/// Query parameters sent by the UI to the existing appointments API.
/// Filtering, searching, sorting and paging are all executed by the API/SQL layer.
/// </summary>
public sealed class AppointmentQuery
{
    public string? Status { get; set; }
    public string? Filter { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; }
}
