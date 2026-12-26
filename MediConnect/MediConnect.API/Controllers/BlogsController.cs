using MediConnect.API.Services.Blog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Xml.Linq;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/blogs")]
public class BlogsController : ControllerBase
{
    private readonly BlogService _service;
    private readonly IConfiguration _configuration;
    public BlogsController(BlogService service, IConfiguration configuration) { _service = service; _configuration = configuration; }

    [HttpGet("categories")]
    [AllowAnonymous]
    public async Task<IActionResult> Categories()
    {
        return Ok(await _service.GetCategoriesWithCountAsync());
    }

    [HttpGet("published")]
    [AllowAnonymous]
    public async Task<IActionResult> Published([FromQuery] string? search, [FromQuery] int? categoryId, [FromQuery] int page = 1, [FromQuery] int pageSize = 9, [FromQuery] int? take = null)
    {
        if (take.HasValue && take.Value > 0 && string.IsNullOrWhiteSpace(search) && !categoryId.HasValue && page == 1)
        {
            // backward compatible simple list for existing callers
            return Ok(await _service.GetPublishedAsync(Math.Clamp(take.Value, 1, 50)));
        }

        var result = await _service.GetPublishedPagedAsync(search, categoryId, page, pageSize);
        return Ok(result);
    }

    [HttpGet("sitemap.xml")]
    [AllowAnonymous]
    public async Task<IActionResult> Sitemap()
    {
        var baseUrl = (_configuration["PublicSite:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}").TrimEnd('/');
        var items = await _service.GetSitemapItemsAsync();
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(ns + "urlset",
                new XElement(ns + "url",
                    new XElement(ns + "loc", baseUrl + "/"),
                    new XElement(ns + "changefreq", "weekly"),
                    new XElement(ns + "priority", "1.0")
                ),
                new XElement(ns + "url",
                    new XElement(ns + "loc", baseUrl + "/Blog"),
                    new XElement(ns + "changefreq", "daily"),
                    new XElement(ns + "priority", "0.9")
                ),
                items.Select(item => new XElement(ns + "url",
                    new XElement(ns + "loc", baseUrl + "/Blog/Details/" + Uri.EscapeDataString(item.Slug)),
                    new XElement(ns + "lastmod", (item.PublishedAt ?? item.CreatedAt).ToUniversalTime().ToString("yyyy-MM-dd")),
                    new XElement(ns + "changefreq", "weekly"),
                    new XElement(ns + "priority", "0.8")
                ))
            )
        );
        return Content(doc.Declaration + Environment.NewLine + doc.ToString(), "application/xml", Encoding.UTF8);
    }

    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<IActionResult> BySlug(string slug)
    {
        var item = await _service.GetPublishedBySlugAsync(slug);
        if (item == null) return NotFound(new { message = "Blog post not found." });
        return Ok(item);
    }

    [HttpGet("{slug}/detail")]
    [AllowAnonymous]
    public async Task<IActionResult> BySlugDetail(string slug)
    {
        var item = await _service.GetPublishedBySlugAsync(slug);
        if (item == null) return NotFound(new { message = "Blog post not found." });
        var related = await _service.GetRelatedAsync(item.BlogCategoryId, item.BlogPostId, 3);
        return Ok(new { post = item, related });
    }

    [HttpGet("by-content/{contentId:long}")]
    [Authorize]
    public async Task<IActionResult> ByContentId(long contentId)
    {
        var item = await _service.GetByContentIdAsync(contentId);
        if (item == null) return NotFound(new { message = "Blog post not found." });
        return Ok(item);
    }

    [HttpGet("categories/admin")]
    [Authorize]
    public async Task<IActionResult> CategoriesAdmin()
    {
        return Ok(await _service.GetAllCategoriesForAdminAsync());
    }

    [HttpPost("categories")]
    [Authorize]
    public async Task<IActionResult> CreateCategory([FromBody] MediConnect.API.ViewModels.Blog.BlogCategoryVM vm)
    {
        var (ok, message, id) = await _service.SaveCategoryAsync(vm);
        if (!ok) return BadRequest(new { message });
        return Ok(new { message, id });
    }

    [HttpPut("categories/{id:int}")]
    [Authorize]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] MediConnect.API.ViewModels.Blog.BlogCategoryVM vm)
    {
        vm.BlogCategoryId = id;
        var (ok, message, _) = await _service.SaveCategoryAsync(vm);
        if (!ok) return BadRequest(new { message });
        return Ok(new { message });
    }

    [HttpDelete("categories/{id:int}")]
    [Authorize]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var (ok, message) = await _service.DeleteCategoryAsync(id);
        if (!ok) return BadRequest(new { message });
        return Ok(new { message });
    }
}

