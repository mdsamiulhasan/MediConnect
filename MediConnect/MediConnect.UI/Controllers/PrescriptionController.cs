using MediConnect.UI.Models.Prescription;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MediConnect.UI.Controllers;

public class PrescriptionController : Controller
{
    private readonly PrescriptionApiClient _api;
    private readonly DoctorApiClient _doctors;
    private readonly PatientApiClient _patients;
    private readonly UserSessionService _session;

    public PrescriptionController(PrescriptionApiClient api, DoctorApiClient doctors, PatientApiClient patients, UserSessionService session)
    { _api = api; _doctors = doctors; _patients = patients; _session = session; }

    private IActionResult? EnsureAuth() => _session.IsAuthenticated ? null : RedirectToAction("Login", "Account");

    public async Task<IActionResult> Index()
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetAllAsync(_session.GetAccessToken());
        ViewBag.ErrorMessage = ok ? null : error;
        return View(data ?? new List<PrescriptionVM>());
    }

    public async Task<IActionResult> Details(long id)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        var (ok, data, error) = await _api.GetByIdAsync(id, _session.GetAccessToken());
        if (!ok || data == null) { TempData["ErrorMessage"] = error ?? "Prescription not found."; return RedirectToAction(nameof(Index)); }
        return View(data);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        await LoadLookupsAsync();
        return View(new CreatePrescriptionVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreatePrescriptionVM model)
    {
        var auth = EnsureAuth(); if (auth != null) return auth;
        model.Details = (model.Details ?? new()).Where(d => !string.IsNullOrWhiteSpace(d.MedicineName)).ToList();
        if (model.Details.Count == 0) ModelState.AddModelError(string.Empty, "Add at least one medicine.");
        if (!ModelState.IsValid) { if (model.Details.Count == 0) model.Details = Enumerable.Range(0,5).Select(_=>new CreatePrescriptionDetailVM()).ToList(); await LoadLookupsAsync(); return View(model); }

        var payload = new {
            doctorId = model.DoctorId,
            patientId = model.PatientId,
            appointmentId = model.AppointmentId,
            prescriptionDate = model.PrescriptionDate,
            diagnosis = model.Diagnosis,
            advice = model.Advice,
            followUpDate = model.FollowUpDate,
            details = model.Details.Select((d,i)=> new { medicineName=d.MedicineName, strength=d.Strength, dosage=d.Dosage, frequency=d.Frequency, duration=d.Duration, instructions=d.Instructions, sortOrder=i })
        };
        var (ok, error) = await _api.CreateAsync(payload, _session.GetAccessToken());
        if (!ok) { ModelState.AddModelError(string.Empty, error ?? "Failed to create prescription."); if (model.Details.Count == 0) model.Details = Enumerable.Range(0,5).Select(_=>new CreatePrescriptionDetailVM()).ToList(); await LoadLookupsAsync(); return View(model); }
        TempData["SuccessMessage"] = "Prescription created."; return RedirectToAction(nameof(Index));
    }

    private async Task LoadLookupsAsync()
    {
        var token = _session.GetAccessToken();
        var docs = await _doctors.GetAllAsync(token);
        var pats = await _patients.GetAllAsync(token);
        ViewBag.Doctors = (docs.Ok && docs.Data != null ? docs.Data : new()).Where(d=>d.IsActive).Select(d => new SelectListItem { Value = d.DoctorId.ToString(), Text = d.FullName }).ToList();
        ViewBag.Patients = (pats.Ok && pats.Data != null ? pats.Data : new()).Where(p=>p.IsActive).Select(p => new SelectListItem { Value = p.PatientId.ToString(), Text = $"{p.PatientName} ({p.PatientCode})" }).ToList();
    }
}
