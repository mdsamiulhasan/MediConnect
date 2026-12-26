using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class GalleryController : Controller
{
    private readonly PublicDoctorApiClient _api;
    private readonly IConfiguration _config;
    public GalleryController(PublicDoctorApiClient api, IConfiguration config) { _api = api; _config = config; }

    [HttpGet("/Gallery/Photos")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Photos()
    {
        var data = await _api.GetPublicGalleryAsync();
        ViewBag.ApiBase = (_config["ApiSettings:BaseUrl"] ?? "http://localhost:5042/").TrimEnd('/');
        return View(data?.Photos ?? new List<MediConnect.UI.Models.PublicGalleryItemVM>());
    }

    [HttpGet("/Gallery/Videos")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Videos()
    {
        var data = await _api.GetPublicGalleryAsync();
        ViewBag.ApiBase = (_config["ApiSettings:BaseUrl"] ?? "http://localhost:5042/").TrimEnd('/');
        return View(data?.Videos ?? new List<MediConnect.UI.Models.PublicGalleryItemVM>());
    }
}
