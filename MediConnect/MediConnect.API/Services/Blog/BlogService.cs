using MediConnect.API.Repositories.Blog;
using MediConnect.API.ViewModels.Blog;

namespace MediConnect.API.Services.Blog;

public class BlogService
{
    private readonly BlogRepository _repo;
    public BlogService(BlogRepository repo) { _repo = repo; }

    public async Task<List<BlogCategoryVM>> GetCategoriesAsync()
    {
        var list = await _repo.GetActiveCategoriesAsync();
        return list.Select(c => new BlogCategoryVM
        {
            BlogCategoryId = c.BlogCategoryId,
            CategoryName = c.CategoryName,
            Slug = c.Slug
        }).ToList();
    }

    public async Task<List<BlogCategoryCountVM>> GetCategoriesWithCountAsync()
    {
        var list = await _repo.GetActiveCategoriesWithPublishedCountAsync();
        return list.Select(x => new BlogCategoryCountVM
        {
            BlogCategoryId = x.Category.BlogCategoryId,
            CategoryName = x.Category.CategoryName,
            Slug = x.Category.Slug,
            PostCount = x.PostCount
        }).ToList();
    }

    public async Task<BlogPagedResultVM> GetPublishedPagedAsync(string? search, int? categoryId, int page, int pageSize)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize switch { 6 => 6, 9 => 9, 12 => 12, _ => 9 };
        var (items, total) = await _repo.GetPublishedPagedAsync(search, categoryId, page, pageSize);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        if (page > totalPages) page = totalPages;
        if (page < 1) page = 1;
        if (page != 1 && items.Count == 0 && total > 0)
        {
            (items, total) = await _repo.GetPublishedPagedAsync(search, categoryId, page, pageSize);
        }

        return new BlogPagedResultVM
        {
            Items = items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
            Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            CategoryId = categoryId
        };
    }

    public async Task<List<BlogPostVM>> GetPublishedAsync(int take = 12)
    {
        var list = await _repo.GetPublishedAsync(take);
        return list.Select(Map).ToList();
    }

    public async Task<BlogPostVM?> GetPublishedBySlugAsync(string slug)
    {
        var item = await _repo.GetPublishedBySlugAsync(slug);
        return item == null ? null : Map(item);
    }

    public async Task<List<BlogPostVM>> GetRelatedAsync(int? categoryId, long excludeBlogPostId, int take = 3)
    {
        var list = await _repo.GetRelatedPublishedAsync(categoryId, excludeBlogPostId, take);
        return list.Select(Map).ToList();
    }

    public async Task<List<BlogPostVM>> GetSitemapItemsAsync()
    {
        var list = await _repo.GetPublishedForSitemapAsync();
        return list.Select(Map).ToList();
    }

    public async Task<BlogPostVM?> GetByContentIdAsync(long contentId)
    {
        var item = await _repo.GetByContentIdAsync(contentId);
        return item == null ? null : Map(item);
    }

    public async Task<List<BlogCategoryVM>> GetAllCategoriesForAdminAsync()
    {
        var list = await _repo.GetAllCategoriesAsync();
        return list.Select(c => new BlogCategoryVM { BlogCategoryId = c.BlogCategoryId, CategoryName = c.CategoryName, Slug = c.Slug }).ToList();
    }

    public async Task<BlogCategoryVM?> GetCategoryByIdAsync(int id)
    {
        var c = await _repo.GetCategoryByIdAsync(id);
        return c == null ? null : new BlogCategoryVM { BlogCategoryId = c.BlogCategoryId, CategoryName = c.CategoryName, Slug = c.Slug };
    }

    public async Task<(bool ok, string message, int? id)> SaveCategoryAsync(BlogCategoryVM vm)
    {
        var name = (vm.CategoryName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name)) return (false, "Category name is required.", null);
        var slug = string.IsNullOrWhiteSpace(vm.Slug) ? GenerateSlug(name) : GenerateSlug(vm.Slug);
        var model = new Models.Blog.BlogCategory { BlogCategoryId = vm.BlogCategoryId, CategoryName = name, Slug = slug, IsActive = true, SortOrder = 0 };
        if (vm.BlogCategoryId > 0)
        {
            var exists = await _repo.GetCategoryByIdAsync(vm.BlogCategoryId);
            if (exists == null) return (false, "Category not found.", null);
            model.IsActive = exists.IsActive;
            model.SortOrder = exists.SortOrder;
            var ok = await _repo.UpdateCategoryAsync(model);
            return ok ? (true, "Category updated.", vm.BlogCategoryId) : (false, "Category not found.", null);
        }
        var newId = await _repo.CreateCategoryAsync(model);
        return (true, "Category created.", newId);
    }

    public async Task<(bool ok, string message)> DeleteCategoryAsync(int id)
    {
        var ok = await _repo.DeleteCategoryAsync(id);
        return ok ? (true, "Category deleted.") : (false, "Category cannot be deleted (it may be in use).");
    }

    private static string GenerateSlug(string text)
    {
        var s = (text ?? string.Empty).Trim().ToLowerInvariant();
        var chars = s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
        s = new string(chars);
        while (s.Contains("--")) s = s.Replace("--", "-");
        s = s.Trim('-');
        return string.IsNullOrWhiteSpace(s) ? "category" : s;
    }

    private static BlogPostVM Map(Models.Blog.BlogPost b) => new()
    {
        BlogPostId = b.BlogPostId,
        ContentId = b.ContentId,
        DoctorId = b.DoctorId,
        BlogCategoryId = b.BlogCategoryId,
        CategoryName = b.CategoryName,
        Title = b.Title,
        Slug = b.Slug,
        Summary = b.Summary,
        Body = b.Body,
        FeaturedImagePath = b.FeaturedImagePath,
        FeaturedImageAltText = b.FeaturedImageAltText,
        Status = b.Status,
        PublishedAt = b.PublishedAt,
        AuthorName = b.AuthorName,
        SeoTitle = b.SeoTitle,
        SeoDescription = b.SeoDescription,
        CreatedAt = b.CreatedAt
    };
}

