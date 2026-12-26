using System.ComponentModel.DataAnnotations;

namespace MediConnect.API.ViewModels.NoticeBoard;

public class SaveNoticeBoardVM : IValidatableObject
{
    [Required(ErrorMessage = "Title is required.")]
    [StringLength(200, ErrorMessage = "Title cannot exceed 200 characters.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Content is required.")]
    public string Content { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Category cannot exceed 50 characters.")]
    public string? Category { get; set; }

    [Range(0, 2, ErrorMessage = "Priority must be Normal (0), High (1), or Urgent (2).")]
    public byte Priority { get; set; }

    public bool IsPinned { get; set; }

    public bool IsPublished { get; set; }

    public DateTime? PublishFromUtc { get; set; }

    public DateTime? PublishToUtc { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PublishFromUtc.HasValue && PublishToUtc.HasValue && PublishToUtc.Value < PublishFromUtc.Value)
        {
            yield return new ValidationResult(
                "Publish end date/time cannot be earlier than publish start date/time.",
                new[] { nameof(PublishToUtc) });
        }
    }
}

public class ToggleNoticeFlagVM
{
    public bool Value { get; set; }
}
