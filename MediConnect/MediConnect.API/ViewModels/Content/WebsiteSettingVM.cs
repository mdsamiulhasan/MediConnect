namespace MediConnect.API.ViewModels.Content;

public class WebsiteSettingVM
{
    public int SettingId { get; set; }
    public string SettingKey { get; set; } = string.Empty;
    public string? SettingValue { get; set; }
    public string? Description { get; set; }
    public DateTime? ModifiedAt { get; set; }
}
