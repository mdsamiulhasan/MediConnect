using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MediConnect.UI.Models;
using MediConnect.UI.Services;

namespace MediConnect.UI.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly PublicDoctorApiClient _doctors;
    private readonly NoticeBoardApiClient _notices;
    private readonly IConfiguration _configuration;

    public HomeController(ILogger<HomeController> logger, PublicDoctorApiClient doctors, NoticeBoardApiClient notices, IConfiguration configuration)
    {
        _logger = logger;
        _doctors = doctors;
        _notices = notices;
        _configuration = configuration;
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index()
    {
        var vm = new HomeIndexVM();
        try
        {
            vm.Doctor = await _doctors.GetSiteProfileAsync();
            var page = await _doctors.SearchAsync(null, null, 1, 4);
            ViewBag.FeaturedDoctors = page?.Items ?? new List<PublicDoctorVM>();
            ViewBag.DirectoryUnavailable = page is null;
        }
        catch (HttpRequestException)
        {
            ViewBag.FeaturedDoctors = new List<PublicDoctorVM>();
            ViewBag.DirectoryUnavailable = true;
        }

        try
        {
            var gallery = await _doctors.GetPublicGalleryAsync();
            if (gallery != null)
            {
                vm.Photos = gallery.Photos ?? new List<PublicGalleryItemVM>();
                vm.Videos = gallery.Videos ?? new List<PublicGalleryItemVM>();
            }
        }
        catch
        {
            // Gallery is non-critical for home page; keep page rendering with empty galleries.
            vm.Photos = new List<PublicGalleryItemVM>();
            vm.Videos = new List<PublicGalleryItemVM>();
        }

        try
        {
            // Load all published blog posts so any newly published or updated article appears on Home immediately.
            vm.Blogs = await _doctors.GetPublishedBlogsAsync(50);
        }
        catch
        {
            vm.Blogs = new List<MediConnect.UI.Models.Blog.BlogPostVM>();
        }

        try
        {
            vm.Notices = await _notices.GetActivePublicAsync(HttpContext.RequestAborted);
        }
        catch
        {
            vm.Notices = new List<MediConnect.UI.Models.NoticeBoard.NoticeBoardVM>();
        }

        return View(vm);
    }

    public IActionResult Contact()
    {
        ViewData["ContactEmail"] = _configuration["PublicContact:Email"];
        ViewData["ContactPhone"] = _configuration["PublicContact:Phone"];
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
