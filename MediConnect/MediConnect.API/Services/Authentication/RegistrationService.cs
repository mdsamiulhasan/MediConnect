using MediConnect.API.Models.Authentication;
using MediConnect.API.Repositories.Authentication;
using MediConnect.API.ViewModels.Authentication;
using MediConnect.API.Services.Notifications;

namespace MediConnect.API.Services.Authentication;

public class RegistrationService
{
    private readonly RegistrationRepository _registrationRepository;
    private readonly PasswordHashingService _passwordHashingService;
    private readonly NotificationService _notifications;

    public RegistrationService(
        RegistrationRepository registrationRepository,
        PasswordHashingService passwordHashingService,
        NotificationService notifications)
    {
        _registrationRepository = registrationRepository;
        _passwordHashingService = passwordHashingService;
        _notifications = notifications;
    }

    public async Task<RegistrationResult> RegisterAsync(RegisterRequestVM request)
    {
        var normalizedUserName = request.UserName.Trim().ToUpperInvariant();
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();

        var user = new AppUser
        {
            FullName = request.FullName.Trim(),
            UserName = request.UserName.Trim(),
            NormalizedUserName = normalizedUserName,
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            SecurityStamp = Guid.NewGuid(),
            IsEmailConfirmed = false,
            IsActive = true,
            IsDeleted = false,
            AccessFailedCount = 0,
            LockoutEnabled = true,
            CreatedAt = DateTime.UtcNow
        };

        user.PasswordHash = _passwordHashingService.HashPassword(user, request.Password);

        var result = await _registrationRepository.RegisterAsync(user);
        if (result.Success) await _notifications.UserRegisteredAsync(result.UserId);
        return result;
    }
}
