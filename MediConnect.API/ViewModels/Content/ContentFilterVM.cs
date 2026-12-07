namespace MediConnect.API.ViewModels.Content;

public class ContentFilterVM
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public string? ContentType { get; set; }
    public string? ContentStatus { get; set; }
    public int? DoctorId { get; set; }
}
