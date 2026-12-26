namespace MediConnect.API.ViewModels.Authentication;

public class AuthResponseVM
{
    public bool Success { get; set; }

    public string Message { get; set; } = string.Empty;

    public object? Data { get; set; }
}