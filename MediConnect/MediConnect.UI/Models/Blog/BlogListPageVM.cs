namespace MediConnect.UI.Models.Blog;

public class BlogListPageVM
{
    public List<BlogPostVM> Items { get; set; } = new();
    public List<BlogCategoryCountVM> Categories { get; set; } = new();
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 9;
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string? ApiBase { get; set; }
}

public class BlogCategoryCountVM
{
    public int BlogCategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public int PostCount { get; set; }
}

public class BlogDetailPageVM
{
    public BlogPostVM Post { get; set; } = new();
    public List<BlogPostVM> Related { get; set; } = new();
    public string ApiBase { get; set; } = string.Empty;
    public string CanonicalUrl { get; set; } = string.Empty;
}
