namespace MediConnect.API.Models.Content;

public sealed class ContentAccessUser
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool CanView { get; set; }
    public bool CanDownload { get; set; }
}

public sealed class ContentAccessRole
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool CanView { get; set; }
    public bool CanDownload { get; set; }
}

public sealed class ContentAccessUserOption
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public sealed class ContentAccessRoleOption
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
}
