using MediConnect.UI.Models.Blog;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class BlogController : Controller
{
    private readonly PublicDoctorApiClient _publicDoctorApiClient;
    private readonly IConfiguration _configuration;

    public BlogController(PublicDoctorApiClient publicDoctorApiClient, IConfiguration configuration)
    {
        _publicDoctorApiClient = publicDoctorApiClient;
        _configuration = configuration;
    }

    [HttpGet("/Blog")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(string? search, int? categoryId, int page = 1, int pageSize = 9)
    {
        var allowed = new[] { 6, 9, 12 };
        if (!allowed.Contains(pageSize)) pageSize = 9;
        if (page < 1) page = 1;

        var paged = await _publicDoctorApiClient.GetBlogPageAsync(search, categoryId, page, pageSize) ?? new BlogListPageVM();
        paged.Categories = await _publicDoctorApiClient.GetBlogCategoriesAsync();
        paged.Search = search;
        paged.CategoryId = categoryId;
        paged.PageSize = pageSize;
        if (paged.Page < 1) paged.Page = 1;
        paged.ApiBase = (_configuration["ApiSettings:BaseUrl"] ?? "http://localhost:5042/").TrimEnd('/');
        paged.CategoryName = categoryId.HasValue
            ? paged.Categories.FirstOrDefault(c => c.BlogCategoryId == categoryId.Value)?.CategoryName
            : null;
        ViewBag.CanonicalUrl = BuildPublicUrl("/Blog");
        return View(paged);
    }

    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Sitemap()
    {
        var apiBase = (_configuration["ApiSettings:BaseUrl"] ?? "http://localhost:5042/").TrimEnd('/');
        try
        {
            using var http = new HttpClient();
            var xml = await http.GetStringAsync(apiBase + "/api/blogs/sitemap.xml");
            return Content(xml, "application/xml", System.Text.Encoding.UTF8);
        }
        catch
        {
            return Content("<?xml version=\"1.0\" encoding=\"utf-8\"?><urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"></urlset>", "application/xml");
        }
    }

    [HttpGet("/Blog/Details/{slug}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Details(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return NotFound();
        var detail = await _publicDoctorApiClient.GetBlogDetailAsync(slug);
        if (detail?.Post == null)
        {
            // fallback to simple endpoint
            var post = await _publicDoctorApiClient.GetBlogBySlugAsync(slug);
            if (post == null) return NotFound();
            detail = new BlogDetailPageVM { Post = post, Related = new List<BlogPostVM>() };
        }

        detail.ApiBase = (_configuration["ApiSettings:BaseUrl"] ?? "http://localhost:5042/").TrimEnd('/');
        detail.CanonicalUrl = BuildPublicUrl($"/Blog/Details/{Uri.EscapeDataString(detail.Post.Slug)}");
        ViewBag.CanonicalUrl = detail.CanonicalUrl;
        return View(detail);
    }

    private string BuildPublicUrl(string path)
    {
        var configured = _configuration["PublicSite:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.TrimEnd('/') + path;
        return $"{Request.Scheme}://{Request.Host}{path}";
    }
}
