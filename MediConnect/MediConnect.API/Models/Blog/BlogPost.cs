namespace MediConnect.API.Models.Blog;

public class BlogPost
{
    public long BlogPostId { get; set; }
    public long? ContentId { get; set; }
    public int DoctorId { get; set; }
    public int? BlogCategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string Body { get; set; } = string.Empty;
    public string? FeaturedImagePath { get; set; }
    public string? FeaturedImageAltText { get; set; }
    public string Status { get; set; } = "Draft";
    public DateTime? PublishedAt { get; set; }
    public string? AuthorName { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
    public int? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}
