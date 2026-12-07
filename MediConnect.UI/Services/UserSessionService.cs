using System.Text.Json;
using MediConnect.UI.Models;

namespace MediConnect.UI.Services;

/// <summary>
/// Keeps the API tokens on the server (session state) so they are never written
/// into HTML or JavaScript. The browser only receives an HttpOnly session cookie.
/// </summary>
public class UserSessionService
{
    private const string AccessTokenKey = "mc.access_token";
    private const string RefreshTokenKey = "mc.refresh_token";
    private const string UserIdKey = "mc.user_id";
    private const string UserNameKey = "mc.user_name";
    private const string FullNameKey = "mc.full_name";
    private const string RolesKey = "mc.roles";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public UserSessionService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ISession? Session => _httpContextAccessor.HttpContext?.Session;

    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(GetAccessToken());

    public string? UserName => Session?.GetString(UserNameKey);

    public string? FullName => Session?.GetString(FullNameKey);

    public string? GetAccessToken() => Session?.GetString(AccessTokenKey);

    public string? GetRefreshToken() => Session?.GetString(RefreshTokenKey);

    public IReadOnlyList<string> Roles
    {
        get
        {
            var json = Session?.GetString(RolesKey);
            if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
            try { return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>(); }
            catch (JsonException) { return Array.Empty<string>(); }
        }
    }

    public bool IsSuperAdmin => Roles.Any(role =>
        string.Equals(role.Replace(" ", string.Empty), "SUPERADMIN", StringComparison.OrdinalIgnoreCase));

    public bool IsDoctor => Roles.Any(role =>
        string.Equals(role, "Doctor", StringComparison.OrdinalIgnoreCase));

    public void SignIn(LoginResult result)
    {
        var session = Session;
        if (session == null || string.IsNullOrWhiteSpace(result.AccessToken))
        {
            return;
        }

        session.SetString(AccessTokenKey, result.AccessToken);
        session.SetString(RefreshTokenKey, result.RefreshToken);
        session.SetString(UserIdKey, result.UserId.ToString());
        session.SetString(UserNameKey, result.UserName);
        session.SetString(FullNameKey, result.FullName);
        session.SetString(RolesKey, JsonSerializer.Serialize(result.Roles));
    }

    public void SignOut()
    {
        Session?.Clear();
    }
}
