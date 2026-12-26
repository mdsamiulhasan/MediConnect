using MediConnect.UI.Models.Role;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class RolesController : Controller
{
    private readonly RoleApiClient _roleApiClient;
    private readonly UserSessionService _session;
    public RolesController(RoleApiClient roleApiClient, UserSessionService session) { _roleApiClient = roleApiClient; _session = session; }

    private IActionResult? EnsureAuth() => _session.IsAuthenticated ? null : RedirectToAction("Login", "Account");

    public async Task<IActionResult> Index()
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _roleApiClient.GetAllAsync(_session.GetAccessToken());
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data ?? new List<RoleVM>());
    }

    [HttpGet]
    public IActionResult Create() { var auth = EnsureAuth(); if (auth != null) return auth; return View(new RoleEditVM()); }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoleEditVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        if (!ModelState.IsValid) return View(model);
        var (ok, error) = await _roleApiClient.CreateAsync(new { roleName = model.RoleName, description = model.Description, isActive = model.IsActive }, _session.GetAccessToken());
        if (!ok) { ModelState.AddModelError(string.Empty, error ?? "Failed to create role."); return View(model); }
        TempData["SuccessMessage"] = "Role created."; return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _roleApiClient.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || data == null) { TempData["ErrorMessage"] = error ?? "Role not found."; return RedirectToAction(nameof(Index)); }
        return View(new RoleEditVM { RoleId = data.RoleId, RoleName = data.RoleName, Description = data.Description, IsActive = data.IsActive });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RoleEditVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        if (!ModelState.IsValid) { model.RoleId = id; return View(model); }
        var (ok, error) = await _roleApiClient.UpdateAsync(id, new { roleName = model.RoleName, description = model.Description, isActive = model.IsActive }, _session.GetAccessToken());
        if (!ok) { ModelState.AddModelError(string.Empty, error ?? "Failed to update role."); model.RoleId = id; return View(model); }
        TempData["SuccessMessage"] = "Role updated."; return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, bool isActive)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, error) = await _roleApiClient.SetStatusAsync(id, isActive, _session.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Role status updated." : (error ?? "Failed to update status.");
        return RedirectToAction(nameof(Index));
    }
}
