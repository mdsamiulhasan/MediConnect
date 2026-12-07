using MediConnect.UI.Models.Patient;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public class PatientController : Controller
{
    private readonly PatientApiClient _patientApiClient;
    private readonly UserSessionService _userSession;

    public PatientController(PatientApiClient patientApiClient, UserSessionService userSession)
    {
        _patientApiClient = patientApiClient;
        _userSession = userSession;
    }

    private IActionResult? EnsureAuthenticated()
    {
        if (!_userSession.IsAuthenticated) return RedirectToAction("Login", "Account");
        return null;
    }

    public async Task<IActionResult> Index()
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _patientApiClient.GetAllAsync(token);
        ViewBag.ErrorMessage = ok ? null : (error ?? "Unable to load patients.");
        return View(data ?? new List<PatientProfileVM>());
    }

    public async Task<IActionResult> Details(long id)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _patientApiClient.GetByIdAsync(id, token);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Patient not found.";
            return RedirectToAction(nameof(Index));
        }
        return View(data);
    }

    [HttpGet]
    public IActionResult Create()
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;
        return View(new PatientEditVM { IsActive = true });
    }

    [HttpPost]
    public async Task<IActionResult> Create(PatientEditVM model)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        if (string.IsNullOrWhiteSpace(model.PatientCode))
        {
            ModelState.AddModelError(nameof(model.PatientCode), "Patient code is required.");
        }
        if (!ModelState.IsValid) return View(model);

        var token = _userSession.GetAccessToken();
        var payload = new
        {
            patientCode = model.PatientCode,
            patientName = model.PatientName,
            gender = model.Gender,
            dateOfBirth = model.DateOfBirth,
            phone = model.Phone,
            email = model.Email,
            address = model.Address,
            emergencyContactName = model.EmergencyContactName,
            emergencyContactPhone = model.EmergencyContactPhone,
            userId = model.UserId,
            isActive = model.IsActive
        };
        var (ok, error) = await _patientApiClient.CreateAsync(payload, token);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Failed to create patient.");
            return View(model);
        }
        TempData["SuccessMessage"] = "Patient created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _patientApiClient.GetByIdAsync(id, token);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Patient not found.";
            return RedirectToAction(nameof(Index));
        }
        var vm = new PatientEditVM
        {
            PatientId = data.PatientId,
            PatientCode = data.PatientCode,
            PatientName = data.PatientName,
            Gender = data.Gender,
            DateOfBirth = data.DateOfBirth,
            Phone = data.Phone,
            Email = data.Email,
            Address = data.Address,
            EmergencyContactName = data.EmergencyContactName,
            EmergencyContactPhone = data.EmergencyContactPhone,
            IsActive = data.IsActive,
            UserId = data.UserId
        };
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(long id, PatientEditVM model)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        if (!ModelState.IsValid)
        {
            model.PatientId = id;
            return View(model);
        }

        var token = _userSession.GetAccessToken();
        var payload = new
        {
            patientName = model.PatientName,
            gender = model.Gender,
            dateOfBirth = model.DateOfBirth,
            phone = model.Phone,
            email = model.Email,
            address = model.Address,
            emergencyContactName = model.EmergencyContactName,
            emergencyContactPhone = model.EmergencyContactPhone
        };
        var (ok, error) = await _patientApiClient.UpdateAsync(id, payload, token);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Failed to update patient.");
            model.PatientId = id;
            return View(model);
        }
        TempData["SuccessMessage"] = "Patient updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(long id, bool isActive)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, error) = await _patientApiClient.SetStatusAsync(id, isActive, token);
        if (!ok) TempData["ErrorMessage"] = error ?? "Failed to update status.";
        else TempData["SuccessMessage"] = "Status updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> MyProfile()
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _patientApiClient.GetMyProfileAsync(token);
        if (!ok || data == null)
        {
            ViewBag.ErrorMessage = error ?? "No patient profile found.";
            return View((PatientEditVM?)null);
        }
        var vm = new PatientEditVM
        {
            PatientId = data.PatientId,
            PatientCode = data.PatientCode,
            PatientName = data.PatientName,
            Gender = data.Gender,
            DateOfBirth = data.DateOfBirth,
            Phone = data.Phone,
            Email = data.Email,
            Address = data.Address,
            EmergencyContactName = data.EmergencyContactName,
            EmergencyContactPhone = data.EmergencyContactPhone,
            IsActive = data.IsActive,
            UserId = data.UserId
        };
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> MyProfile(PatientEditVM model)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        if (!ModelState.IsValid) return View(model);

        var token = _userSession.GetAccessToken();
        var payload = new
        {
            patientName = model.PatientName,
            gender = model.Gender,
            dateOfBirth = model.DateOfBirth,
            phone = model.Phone,
            email = model.Email,
            address = model.Address,
            emergencyContactName = model.EmergencyContactName,
            emergencyContactPhone = model.EmergencyContactPhone
        };
        var (ok, error) = await _patientApiClient.UpdateMyProfileAsync(payload, token);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Failed to update profile.");
            return View(model);
        }
        TempData["SuccessMessage"] = "Profile updated successfully.";
        return RedirectToAction(nameof(MyProfile));
    }
}
