namespace MediConnect.API.Models.Blog;

public class BlogCategory
{
    public int BlogCategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
}
