namespace MediConnect.API.ViewModels.Blog;

public class BlogPagedResultVM
{
    public List<BlogPostVM> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
}

public class BlogCategoryCountVM
{
    public int BlogCategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public int PostCount { get; set; }
}
