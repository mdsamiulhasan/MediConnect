using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MediConnect.UI.Models;
using MediConnect.UI.Services;

namespace MediConnect.UI.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly PublicDoctorApiClient _doctors;
    private readonly IConfiguration _configuration;

    public HomeController(ILogger<HomeController> logger, PublicDoctorApiClient doctors, IConfiguration configuration)
    {
        _logger = logger;
        _doctors = doctors;
        _configuration = configuration;
    }

    public async Task<IActionResult> Index()
    {
        try
        {
            var page = await _doctors.SearchAsync(null, null, 1, 4);
            ViewBag.FeaturedDoctors = page?.Items ?? new List<PublicDoctorVM>();
            ViewBag.DirectoryUnavailable = page is null;
        }
        catch (HttpRequestException) { ViewBag.FeaturedDoctors = new List<PublicDoctorVM>(); ViewBag.DirectoryUnavailable = true; }
        return View();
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
