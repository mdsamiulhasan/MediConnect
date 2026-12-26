using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models.NoticeBoard;

public class SaveNoticeBoardVM : IValidatableObject
{
    public int NoticeBoardId { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [StringLength(200, ErrorMessage = "Title cannot exceed 200 characters.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Content is required.")]
    public string Content { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Category cannot exceed 50 characters.")]
    public string? Category { get; set; }

    [Range(0, 2, ErrorMessage = "Please select a valid priority.")]
    public byte Priority { get; set; }

    [Display(Name = "Pin to top")]
    public bool IsPinned { get; set; }

    [Display(Name = "Publish immediately")]
    public bool IsPublished { get; set; }

    [Display(Name = "Publish from (local time)")]
    public DateTime? PublishFromLocal { get; set; }

    [Display(Name = "Publish until (local time)")]
    public DateTime? PublishToLocal { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PublishFromLocal.HasValue && PublishToLocal.HasValue && PublishToLocal.Value < PublishFromLocal.Value)
        {
            yield return new ValidationResult(
                "Publish end date/time cannot be earlier than publish start date/time.",
                new[] { nameof(PublishToLocal) });
        }
    }
}
