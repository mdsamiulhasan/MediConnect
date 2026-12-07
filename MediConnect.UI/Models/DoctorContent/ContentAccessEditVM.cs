using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models.DoctorContent;

public sealed class ContentAccessEditVM
{
    public long ContentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentStatus { get; set; } = string.Empty;

    [Required]
    public string Visibility { get; set; } = "Private";

    [Required]
    public string RowVersion { get; set; } = string.Empty;

    public string? Search { get; set; }
    public List<ContentAccessUserVM> AuthorizedUsers { get; set; } = new();
    public List<ContentAccessRoleVM> AuthorizedRoles { get; set; } = new();
    public List<ContentAccessUserOptionVM> AvailableUsers { get; set; } = new();
    public List<ContentAccessRoleOptionVM> AvailableRoles { get; set; } = new();
}

public sealed class ContentAccessVM
{
    public long ContentId { get; set; }
    public string Visibility { get; set; } = string.Empty;
    public string? RowVersion { get; set; }
    public List<ContentAccessUserVM> Users { get; set; } = new();
    public List<ContentAccessRoleVM> Roles { get; set; } = new();
}

public sealed class ContentAccessUserVM
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool CanView { get; set; }
    public bool CanDownload { get; set; }
}

public sealed class ContentAccessRoleVM
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool CanView { get; set; }
    public bool CanDownload { get; set; }
}

public sealed class ContentAccessUserOptionVM
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public sealed class ContentAccessRoleOptionVM
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
}
