using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.Authorization;

public class CreateMenuVM
{
    [Range(1, int.MaxValue, ErrorMessage = "Parent menu id must be a positive integer.")]
    public int? ParentMenuId { get; set; }

    [Required(AllowEmptyStrings = false)]
    [StringLength(120, MinimumLength = 1)]
    public string MenuName { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    [StringLength(120, MinimumLength = 1)]
    [RegularExpression(
        @"^[A-Za-z0-9._-]+$",
        ErrorMessage = "Menu code may contain letters, digits, dot, underscore and hyphen only.")]
    public string MenuCode { get; set; } = string.Empty;

    [StringLength(300)]
    public string? MenuUrl { get; set; }

    [StringLength(100)]
    public string? Icon { get; set; }

    [Range(-100000, 100000)]
    public int SortOrder { get; set; }

    public bool IsVisible { get; set; } = true;

    public bool IsActive { get; set; } = true;
}
