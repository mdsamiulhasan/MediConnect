using MediConnect.API.Models.Authentication;
using Microsoft.AspNetCore.Identity;

namespace MediConnect.API.Services.Authentication;

public class PasswordHashingService
{
    private readonly PasswordHasher<AppUser> _passwordHasher;

    public PasswordHashingService(PasswordHasher<AppUser> passwordHasher)
    {
        _passwordHasher = passwordHasher;
    }

    public string HashPassword(AppUser user, string password)
    {
        return _passwordHasher.HashPassword(user, password);
    }

    public PasswordVerificationResult VerifyPassword(
        AppUser user,
        string hashedPassword,
        string providedPassword)
    {
        return _passwordHasher.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}