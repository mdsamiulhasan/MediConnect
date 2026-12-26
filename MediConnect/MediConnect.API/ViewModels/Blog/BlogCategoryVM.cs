namespace MediConnect.API.ViewModels.Blog;

public class BlogCategoryVM
{
    public int BlogCategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Slug { get; set; }
}
