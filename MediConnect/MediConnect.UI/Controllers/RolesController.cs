using MediConnect.UI.Models.Role;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class RolesController : Controller
{
    private readonly RoleApiClient _roleApiClient;
    private readonly UserSessionService _session;
    private readonly MenuAdminApiClient _menuApi;
    private readonly AuthApiClient _authApi;
    public RolesController(RoleApiClient roleApiClient, UserSessionService session, MenuAdminApiClient menuApi, AuthApiClient authApi) { _roleApiClient = roleApiClient; _session = session; _menuApi = menuApi; _authApi = authApi; }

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

    [HttpGet]
    public async Task<IActionResult> MenuPermissions(int id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (menusOk, menus, _) = await _menuApi.GetAllAsync(_session.GetAccessToken(), false);
        var (permissionsOk, permissions) = await _menuApi.GetRolePermissionsAsync(id, _session.GetAccessToken());
        if (!menusOk || !permissionsOk) return StatusCode(502);
        ViewBag.RoleId = id;
        ViewBag.AssignedMenuIds = permissions!.Where(p => p.CanView).Select(p => p.MenuId).ToHashSet();
        return View(menus!);
    }

    [HttpGet]
    public async Task<IActionResult> CreateAccount(int id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, role, error) = await _roleApiClient.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || role == null) { TempData["ErrorMessage"] = error ?? "Role not found."; return RedirectToAction(nameof(Index)); }
        return View(new CreateRoleAccountVM { RoleId = id, RoleName = role.RoleName });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAccount(CreateRoleAccountVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (roleOk, role, roleError) = await _roleApiClient.GetByIdAsync(model.RoleId, _session.GetAccessToken());
        if (!roleOk || role == null) { TempData["ErrorMessage"] = roleError ?? "Role not found."; return RedirectToAction(nameof(Index)); }
        model.RoleName = role.RoleName;
        if (!role.IsActive)
        {
            ModelState.AddModelError(string.Empty, "This role is inactive. Activate it before creating an account for the role.");
            return View(model);
        }
        if (!ModelState.IsValid) return View(model);
        var created = await _authApi.RegisterAccountAsync(new { fullName=model.FullName, userName=model.UserName, email=model.Email, phone=model.Phone, password=model.Password, confirmPassword=model.ConfirmPassword });
        if (!created.Ok || !created.UserId.HasValue) { ModelState.AddModelError(string.Empty, created.Message); return View(model); }
        if (!await _menuApi.AssignRoleAsync(created.UserId.Value, model.RoleId, _session.GetAccessToken()))
        {
            TempData["ErrorMessage"] = $"Account was created, but assigning role {role.RoleName} failed. User ID: {created.UserId.Value}. Assign the role from User Roles before the account is used.";
            return RedirectToAction(nameof(Index));
        }
        TempData["SuccessMessage"] = $"Account created and assigned to {role.RoleName}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMenuPermissions(int id, List<int>? menuIds)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var grants = (menuIds ?? new()).Distinct().Select(menuId => new RoleMenuGrantVM { MenuId = menuId, CanView = true }).ToList();
        var ok = await _menuApi.SaveRolePermissionsAsync(id, grants, _session.GetAccessToken());
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok
            ? "Role menu permissions saved."
            : "Unable to save role menu permissions. Check whether Super Admin restrictions prevent the requested change.";
        return RedirectToAction(nameof(MenuPermissions), new { id });
    }
}
