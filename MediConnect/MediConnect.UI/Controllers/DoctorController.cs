using MediConnect.UI.Models.Doctor;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class DoctorController : Controller
{
    private readonly DoctorApiClient _doctorApiClient;
    private readonly UserSessionService _userSession;
    private readonly IWebHostEnvironment _env;

    public DoctorController(DoctorApiClient doctorApiClient, UserSessionService userSession, IWebHostEnvironment env)
    {
        _doctorApiClient = doctorApiClient;
        _userSession = userSession;
        _env = env;
    }

    private async Task<string?> SaveDoctorImageAsync(IFormFile? file, string prefix)
    {
        if (file == null || file.Length == 0) return null;

        const long maxBytes = 5 * 1024 * 1024; // 5 MB
        if (file.Length > maxBytes)
            throw new InvalidOperationException("Profile photo size cannot exceed 5 MB.");

        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };
        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !allowed.Contains(ext))
            throw new InvalidOperationException("Only JPG, PNG, or WEBP image formats are allowed.");

        var folder = Path.Combine(_env.WebRootPath, "uploads", "doctors");
        Directory.CreateDirectory(folder);
        var fileName = $"{prefix}_{DateTime.UtcNow:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(folder, fileName);
        using (var stream = System.IO.File.Create(fullPath))
        {
            await file.CopyToAsync(stream);
        }
        return $"/uploads/doctors/{fileName}";
    }

    private IActionResult? EnsureAuthenticated()
    {
        if (!_userSession.IsAuthenticated)
        {
            return RedirectToAction("Login", "Account");
        }
        return null;
    }

    public async Task<IActionResult> Index()
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _doctorApiClient.GetAllAsync(token);
        if (!ok)
        {
            ViewBag.ErrorMessage = error ?? "Unable to load doctor profiles.";
            return View(new List<DoctorProfileVM>());
        }
        return View(data ?? new List<DoctorProfileVM>());
    }

    public async Task<IActionResult> MyProfile()
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _doctorApiClient.GetMyProfileAsync(token);
        if (!ok)
        {
            ViewBag.ErrorMessage = error ?? "Unable to load your profile.";
            return View((DoctorProfileVM?)null);
        }
        return View(data);
    }

    public async Task<IActionResult> Details(int id)
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _doctorApiClient.GetByIdAsync(id, token);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Doctor profile not found.";
            return RedirectToAction(nameof(Index));
        }
        return View(data);
    }

    [HttpGet]
    public IActionResult Create()
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;
        return View(new DoctorProfileEditVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DoctorProfileEditVM model)
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var profilePath = await SaveDoctorImageAsync(model.ProfileImageFile, "profile");
            var signaturePath = await SaveDoctorImageAsync(model.SignatureImageFile, "signature");
            var aboutPath = await SaveDoctorImageAsync(model.AboutImageFile, "about");
            if (!string.IsNullOrWhiteSpace(profilePath)) model.ProfileImagePath = profilePath;
            if (!string.IsNullOrWhiteSpace(signaturePath)) model.SignatureImagePath = signaturePath;
            if (!string.IsNullOrWhiteSpace(aboutPath)) model.AboutImagePath = aboutPath;
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }

        var token = _userSession.GetAccessToken();
        var payload = new
        {
            userId = (int?)null,
            fullName = model.FullName,
            slug = model.Slug,
            designation = model.Designation,
            primarySpecialty = model.PrimarySpecialty,
            biography = model.Biography,
            profileImagePath = model.ProfileImagePath,
            signatureImagePath = model.SignatureImagePath,
            email = model.Email,
            phone = model.Phone,
            websiteUrl = model.WebsiteUrl,
            facebookUrl = model.FacebookUrl,
            linkedInUrl = model.LinkedInUrl,
            isActive = model.IsActive,
            isPublic = model.IsPublic,
            shortIntroduction = model.ShortIntroduction,
            yearsOfExperience = model.YearsOfExperience,
            aboutImagePath = model.AboutImagePath
        };

        var (ok, error) = await _doctorApiClient.CreateAsync(payload, token);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Failed to create doctor profile.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Doctor profile created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _doctorApiClient.GetByIdAsync(id, token);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Doctor profile not found.";
            return RedirectToAction(nameof(Index));
        }

        var vm = new DoctorProfileEditVM
        {
            DoctorId = data.DoctorId,
            FullName = data.FullName,
            Slug = data.Slug,
            Designation = data.Designation,
            PrimarySpecialty = data.PrimarySpecialty,
            Biography = data.Biography,
            ProfileImagePath = data.ProfileImagePath,
            SignatureImagePath = data.SignatureImagePath,
            Email = data.Email,
            Phone = data.Phone,
            WebsiteUrl = data.WebsiteUrl,
            FacebookUrl = data.FacebookUrl,
            LinkedInUrl = data.LinkedInUrl,
            IsActive = data.IsActive,
            IsPublic = data.IsPublic,
            ShortIntroduction = data.ShortIntroduction,
            YearsOfExperience = data.YearsOfExperience,
            AboutImagePath = data.AboutImagePath
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DoctorProfileEditVM model)
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;

        if (!ModelState.IsValid)
        {
            model.DoctorId = id;
            return View(model);
        }

        try
        {
            var profilePath = await SaveDoctorImageAsync(model.ProfileImageFile, "profile");
            var signaturePath = await SaveDoctorImageAsync(model.SignatureImageFile, "signature");
            var aboutPath = await SaveDoctorImageAsync(model.AboutImageFile, "about");
            if (!string.IsNullOrWhiteSpace(profilePath)) model.ProfileImagePath = profilePath;
            if (!string.IsNullOrWhiteSpace(signaturePath)) model.SignatureImagePath = signaturePath;
            if (!string.IsNullOrWhiteSpace(aboutPath)) model.AboutImagePath = aboutPath;
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.DoctorId = id;
            return View(model);
        }

        var token = _userSession.GetAccessToken();
        var payload = new
        {
            fullName = model.FullName,
            slug = model.Slug,
            designation = model.Designation,
            primarySpecialty = model.PrimarySpecialty,
            biography = model.Biography,
            profileImagePath = model.ProfileImagePath,
            signatureImagePath = model.SignatureImagePath,
            email = model.Email,
            phone = model.Phone,
            websiteUrl = model.WebsiteUrl,
            facebookUrl = model.FacebookUrl,
            linkedInUrl = model.LinkedInUrl,
            isActive = model.IsActive,
            isPublic = model.IsPublic,
            shortIntroduction = model.ShortIntroduction,
            yearsOfExperience = model.YearsOfExperience,
            aboutImagePath = model.AboutImagePath
        };

        var (ok, error) = await _doctorApiClient.UpdateAsync(id, payload, token);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Failed to update doctor profile.");
            model.DoctorId = id;
            return View(model);
        }

        TempData["SuccessMessage"] = "Doctor profile updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(int id, bool isActive)
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;

        var token = _userSession.GetAccessToken();
        var (ok, error) = await _doctorApiClient.SetStatusAsync(id, isActive, token);
        if (!ok)
        {
            TempData["ErrorMessage"] = error ?? "Failed to update status.";
        }
        else
        {
            TempData["SuccessMessage"] = "Status updated successfully.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var authCheck = EnsureAuthenticated();
        if (authCheck != null) return authCheck;

        var token = _userSession.GetAccessToken();
        var (ok, error) = await _doctorApiClient.DeleteAsync(id, token);
        if (!ok)
        {
            TempData["ErrorMessage"] = error ?? "Failed to delete doctor profile.";
        }
        else
        {
            TempData["SuccessMessage"] = "Doctor profile deleted successfully.";
        }
        return RedirectToAction(nameof(Index));
    }
}
