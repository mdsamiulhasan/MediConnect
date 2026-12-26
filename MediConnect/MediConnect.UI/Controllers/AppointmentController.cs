using System.Globalization;
using MediConnect.UI.Models.Appointment;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MediConnect.UI.Controllers;

public class AppointmentController : Controller
{
    private readonly AppointmentApiClient _appointmentApiClient;
    private readonly DoctorApiClient _doctorApiClient;
    private readonly AppointmentRequestApiClient _appointmentRequestApiClient;
    private readonly PublicDoctorApiClient _publicDoctorApiClient;
    private readonly UserSessionService _userSession;

    public AppointmentController(
        AppointmentApiClient appointmentApiClient,
        DoctorApiClient doctorApiClient,
        AppointmentRequestApiClient appointmentRequestApiClient,
        PublicDoctorApiClient publicDoctorApiClient,
        UserSessionService userSession)
    {
        _appointmentApiClient = appointmentApiClient;
        _doctorApiClient = doctorApiClient;
        _appointmentRequestApiClient = appointmentRequestApiClient;
        _publicDoctorApiClient = publicDoctorApiClient;
        _userSession = userSession;
    }

    private IActionResult? EnsureAuthenticated()
    {
        if (!_userSession.IsAuthenticated) return RedirectToAction("Login", "Account");
        return null;
    }

    private const int DefaultPageSize = 10;
    private static readonly int[] PageSizeOptions = { 10, 25, 50, 100 };

    private sealed class AppointmentListState
    {
        public string Mode { get; init; } = "today";
        public DateTime FromDate { get; init; }
        public DateTime ToDate { get; init; }
        public string Search { get; init; } = string.Empty;
        public string SortBy { get; init; } = "date";
        public string SortDir { get; init; } = "desc";
        public int Page { get; init; } = 1;
        public int PageSize { get; init; } = DefaultPageSize;
        public string? ValidationError { get; init; }
    }

    private sealed class AppointmentLoadResult
    {
        public List<AppointmentVM> Items { get; init; } = new();
        public int TotalCount { get; init; }
        public int Page { get; init; } = 1;
        public int PageSize { get; init; }
        public int TotalPages { get; init; } = 1;
        public string? Error { get; init; }
        public string? Info { get; init; }
    }

    public async Task<IActionResult> Index(
        string? filter = null,
        string? dateFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? date = null,
        bool all = false,
        string? search = null,
        string? sortBy = null,
        string? sortDir = null,
        int page = 1,
        int pageSize = DefaultPageSize)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var state = ResolveState(filter, dateFilter, fromDate, toDate, date, all, search, sortBy, sortDir, page, pageSize);
        var result = await LoadAppointmentsAsync(state, fetchAll: false);

        SetListViewBag(state, result);
        if (!string.IsNullOrWhiteSpace(state.ValidationError)) ViewBag.ErrorMessage = state.ValidationError;
        else if (!string.IsNullOrWhiteSpace(result.Error)) ViewBag.ErrorMessage = result.Error;
        if (!string.IsNullOrWhiteSpace(result.Info)) ViewBag.InfoMessage = result.Info;
        return View(result.Items);
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(
        string? filter = null,
        string? dateFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? date = null,
        bool all = false,
        string? search = null,
        string? sortBy = null,
        string? sortDir = null)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var state = ResolveState(filter, dateFilter, fromDate, toDate, date, all, search, sortBy, sortDir, 1, DefaultPageSize);
        if (!string.IsNullOrWhiteSpace(state.ValidationError))
        {
            TempData["ErrorMessage"] = state.ValidationError;
            return RedirectToAction(nameof(Index), BuildIndexRoute(state));
        }

        var result = await LoadAppointmentsAsync(state, fetchAll: true);
        if (!string.IsNullOrWhiteSpace(result.Error))
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction(nameof(Index), BuildIndexRoute(state));
        }

        var bytes = AppointmentExportBuilder.BuildExcel(result.Items, BuildExportLabel(state));
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            BuildExportFileName("xlsx", state));
    }

    [HttpGet]
    public async Task<IActionResult> ExportPdf(
        string? filter = null,
        string? dateFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? date = null,
        bool all = false,
        string? search = null,
        string? sortBy = null,
        string? sortDir = null)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var state = ResolveState(filter, dateFilter, fromDate, toDate, date, all, search, sortBy, sortDir, 1, DefaultPageSize);
        if (!string.IsNullOrWhiteSpace(state.ValidationError))
        {
            TempData["ErrorMessage"] = state.ValidationError;
            return RedirectToAction(nameof(Index), BuildIndexRoute(state));
        }

        var result = await LoadAppointmentsAsync(state, fetchAll: true);
        if (!string.IsNullOrWhiteSpace(result.Error))
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction(nameof(Index), BuildIndexRoute(state));
        }

        var bytes = AppointmentExportBuilder.BuildPdf(result.Items, BuildExportLabel(state));
        return File(
            bytes,
            "application/pdf",
            BuildExportFileName("pdf", state));
    }

    [HttpGet]
    public async Task<IActionResult> Print(
        string? filter = null,
        string? dateFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? date = null,
        bool all = false,
        string? search = null,
        string? sortBy = null,
        string? sortDir = null)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var state = ResolveState(filter, dateFilter, fromDate, toDate, date, all, search, sortBy, sortDir, 1, DefaultPageSize);
        if (!string.IsNullOrWhiteSpace(state.ValidationError))
        {
            TempData["ErrorMessage"] = state.ValidationError;
            return RedirectToAction(nameof(Index), BuildIndexRoute(state));
        }

        var result = await LoadAppointmentsAsync(state, fetchAll: true);
        if (!string.IsNullOrWhiteSpace(result.Error))
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction(nameof(Index), BuildIndexRoute(state));
        }

        ViewBag.Filter = state.Mode;
        ViewBag.FilterLabel = BuildExportLabel(state);
        ViewBag.DateFilterLabel = BuildFilterLabel(state);
        ViewBag.Search = state.Search;
        ViewBag.SortBy = state.SortBy;
        ViewBag.SortDir = state.SortDir;
        ViewBag.TotalCount = result.Items.Count;
        ViewBag.PrintedAt = BangladeshTime.Now.ToString("dd MMM yyyy, hh:mm tt", CultureInfo.InvariantCulture);
        return View(result.Items);
    }

    private async Task<AppointmentLoadResult> LoadAppointmentsAsync(AppointmentListState state, bool fetchAll)
    {
        var token = _userSession.GetAccessToken();
        var query = BuildQuery(state, fetchAll);

        var response = await _appointmentApiClient.QueryAsync(token, query);
        if (!response.Ok)
        {
            // Non-admin roles fall back to their own appointments. The same API/SQL
            // filter, search, sort and paging parameters are still applied there.
            var mine = await _appointmentApiClient.QueryMyAppointmentsAsync(token, query);
            if (!mine.Ok)
            {
                return new AppointmentLoadResult
                {
                    Error = response.Error ?? mine.Error ?? "Unable to load appointments."
                };
            }

            return new AppointmentLoadResult
            {
                Items = mine.Data ?? new List<AppointmentVM>(),
                TotalCount = mine.TotalCount,
                Page = mine.Page,
                PageSize = mine.PageSize,
                TotalPages = CalculateTotalPages(mine.TotalCount, mine.PageSize),
                Info = "Showing your confirmed appointments."
            };
        }

        return new AppointmentLoadResult
        {
            Items = response.Data ?? new List<AppointmentVM>(),
            TotalCount = response.TotalCount,
            Page = response.Page,
            PageSize = response.PageSize,
            TotalPages = CalculateTotalPages(response.TotalCount, response.PageSize)
        };
    }

    private static AppointmentQuery BuildQuery(AppointmentListState state, bool fetchAll)
    {
        var query = new AppointmentQuery
        {
            Status = "Confirmed",
            Filter = state.Mode,
            Search = state.Search,
            SortBy = state.SortBy,
            SortDir = state.SortDir,
            Page = fetchAll ? 1 : state.Page,
            PageSize = fetchAll ? 0 : state.PageSize
        };

        if (state.Mode == "custom")
        {
            query.FromDate = state.FromDate;
            query.ToDate = state.ToDate;
        }

        return query;
    }

    private void SetListViewBag(AppointmentListState state, AppointmentLoadResult result)
    {
        var effectivePage = Math.Max(1, result.Page);
        var effectivePageSize = result.PageSize > 0 ? result.PageSize : state.PageSize;
        var total = Math.Max(0, result.TotalCount);
        var startRecord = total == 0 ? 0 : Math.Min(total, (effectivePage - 1) * effectivePageSize + 1);
        var endRecord = total == 0 ? 0 : Math.Min(total, startRecord + Math.Max(0, result.Items.Count - 1));

        ViewBag.Filter = state.Mode;
        ViewBag.FilterLabel = BuildFilterLabel(state);
        ViewBag.Search = state.Search;
        ViewBag.FromDate = state.FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ViewBag.ToDate = state.ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ViewBag.SortBy = state.SortBy;
        ViewBag.SortDir = state.SortDir;
        ViewBag.Page = effectivePage;
        ViewBag.PageSize = state.PageSize;
        ViewBag.PageSizeOptions = PageSizeOptions;
        ViewBag.TotalCount = total;
        ViewBag.TotalPages = CalculateTotalPages(total, effectivePageSize);
        ViewBag.StartRecord = startRecord;
        ViewBag.EndRecord = endRecord;
        ViewBag.IsToday = state.Mode == "today";
        ViewBag.ShowAll = state.Mode == "all";
    }

    private static int CalculateTotalPages(int totalCount, int pageSize) =>
        pageSize > 0 ? Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize)) : 1;

    private static AppointmentListState ResolveState(
        string? filter,
        string? dateFilter,
        DateTime? fromDate,
        DateTime? toDate,
        string? date,
        bool all,
        string? search,
        string? sortBy,
        string? sortDir,
        int page,
        int pageSize)
    {
        var today = BangladeshTime.Today;
        var rawFilter = !string.IsNullOrWhiteSpace(filter) ? filter : dateFilter;
        string mode;
        DateTime? legacyDate = null;

        if (!string.IsNullOrWhiteSpace(rawFilter))
        {
            mode = NormalizeDateFilterMode(rawFilter);
        }
        else if (all)
        {
            mode = "all";
        }
        else if (!string.IsNullOrWhiteSpace(date))
        {
            var value = date.Trim();
            if (value.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                mode = "all";
            }
            else if (value.Equals("today", StringComparison.OrdinalIgnoreCase))
            {
                mode = "today";
            }
            else if (DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                mode = "custom";
                legacyDate = parsedDate.Date;
            }
            else
            {
                mode = "today";
            }
        }
        else
        {
            mode = "today";
        }

        string? validationError = null;
        DateTime from;
        DateTime to;

        switch (mode)
        {
            case "yesterday":
                from = today.AddDays(-1);
                to = from;
                break;
            case "last7":
                from = today.AddDays(-6);
                to = today;
                break;
            case "thisMonth":
                from = new DateTime(today.Year, today.Month, 1);
                to = from.AddMonths(1).AddDays(-1);
                break;
            case "all":
                // Inputs keep a sensible starting point for switching to a custom range.
                from = today;
                to = today;
                break;
            case "custom":
                var requestedFrom = fromDate?.Date ?? legacyDate;
                var requestedTo = toDate?.Date ?? legacyDate;
                if (!requestedFrom.HasValue || !requestedTo.HasValue)
                {
                    validationError = "Please select both From Date and To Date for a custom range.";
                    mode = "today";
                    from = today;
                    to = today;
                }
                else if (requestedFrom.Value > requestedTo.Value)
                {
                    validationError = "From Date cannot be after To Date.";
                    mode = "today";
                    from = today;
                    to = today;
                }
                else
                {
                    from = requestedFrom.Value;
                    to = requestedTo.Value;
                }
                break;
            case "today":
            default:
                mode = "today";
                from = today;
                to = today;
                break;
        }

        var normalizedSearch = (search ?? string.Empty).Trim();
        var normalizedSort = NormalizeSortBy(sortBy);
        var isSingleDay = mode == "today" || mode == "yesterday" || (mode == "custom" && from == to);
        var defaultDir = isSingleDay ? "asc" : "desc";
        var normalizedDir = string.Equals(sortDir?.Trim(), "asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : string.Equals(sortDir?.Trim(), "desc", StringComparison.OrdinalIgnoreCase)
                ? "desc"
                : defaultDir;

        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, 200);

        return new AppointmentListState
        {
            Mode = mode,
            FromDate = from,
            ToDate = to,
            Search = normalizedSearch,
            SortBy = normalizedSort,
            SortDir = normalizedDir,
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            ValidationError = validationError
        };
    }

    private static string NormalizeDateFilterMode(string raw)
    {
        var compact = new string(raw.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        return compact switch
        {
            "today" => "today",
            "yesterday" => "yesterday",
            "last7" or "last7days" or "7days" or "lastseven" => "last7",
            "thismonth" or "month" or "currentmonth" => "thisMonth",
            "all" or "alldates" or "alltime" => "all",
            "custom" or "customrange" or "range" or "date" or "daterange" => "custom",
            _ => "today"
        };
    }

    private static string NormalizeSortBy(string? sortBy)
    {
        if (string.IsNullOrWhiteSpace(sortBy)) return "date";
        var compact = new string(sortBy.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        return compact switch
        {
            "date" => "date",
            "time" => "time",
            "appointmentno" or "no" => "appointmentNo",
            "doctor" => "doctor",
            "patient" => "patient",
            "phone" => "phone",
            "chamber" => "chamber",
            "status" => "status",
            "createdat" or "created" => "createdAt",
            _ => "date"
        };
    }

    private static string BuildFilterLabel(AppointmentListState state)
    {
        var inv = CultureInfo.InvariantCulture;
        string Format(DateTime value) => value.ToString("dd MMM yyyy", inv);
        var today = BangladeshTime.Today;

        return state.Mode switch
        {
            "today" => $"Today ({Format(today)})",
            "yesterday" => $"Yesterday ({Format(state.FromDate)})",
            "last7" => $"Last 7 Days ({Format(state.FromDate)} - {Format(state.ToDate)})",
            "thisMonth" => $"This Month ({state.FromDate.ToString("MMMM yyyy", inv)})",
            "all" => "All Dates",
            "custom" when state.FromDate.Date == state.ToDate.Date && state.FromDate.Date == today =>
                $"Today ({Format(state.FromDate)})",
            "custom" when state.FromDate.Date == state.ToDate.Date => Format(state.FromDate),
            "custom" => $"{Format(state.FromDate)} - {Format(state.ToDate)}",
            _ => "Today"
        };
    }

    private static string BuildExportLabel(AppointmentListState state)
    {
        var label = BuildFilterLabel(state);
        if (!string.IsNullOrWhiteSpace(state.Search))
            label += $" | Search: {state.Search}";
        return label;
    }

    private static string BuildExportFileName(string extension, AppointmentListState state)
    {
        var inv = CultureInfo.InvariantCulture;
        string F(DateTime value) => value.ToString("yyyy-MM-dd", inv);

        var scope = state.Mode switch
        {
            "today" => "today-" + F(state.FromDate),
            "yesterday" => "yesterday-" + F(state.FromDate),
            "last7" => $"last7-{F(state.FromDate)}-to-{F(state.ToDate)}",
            "thisMonth" => "this-month-" + state.FromDate.ToString("yyyy-MM", inv),
            "custom" when state.FromDate.Date == state.ToDate.Date => "custom-" + F(state.FromDate),
            "custom" => $"custom-{F(state.FromDate)}-to-{F(state.ToDate)}",
            _ => "all"
        };
        return $"appointments-{scope}.{extension}";
    }

    private static object BuildIndexRoute(AppointmentListState state) => new
    {
        filter = state.Mode,
        fromDate = state.Mode == "custom" ? state.FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
        toDate = state.Mode == "custom" ? state.ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
        search = string.IsNullOrWhiteSpace(state.Search) ? null : state.Search,
        sortBy = state.SortBy,
        sortDir = state.SortDir,
        page = state.Page,
        pageSize = state.PageSize
    };

    public async Task<IActionResult> Details(long id)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, data, error) = await _appointmentApiClient.GetByIdAsync(id, token);
        if (!ok || data == null)
        {
            TempData["ErrorMessage"] = error ?? "Appointment not found.";
            return RedirectToAction(nameof(Index));
        }
        return View(data);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        // Public page (no login required). Submits to AppointmentRequests.
        await LoadPublicDoctorsAsync();
        return View(new PublicAppointmentRequestVM { AppointmentDate = DateTime.Today.AddDays(1) });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PublicAppointmentRequestVM model)
    {
        if (!ModelState.IsValid)
        {
            await LoadPublicDoctorsAsync();
            return View(model);
        }

        var (ok, error) = await _appointmentRequestApiClient.SubmitPublicAsync(new
        {
            doctorId = model.DoctorId,
            name = model.Name,
            phone = model.Phone,
            appointmentDate = model.AppointmentDate.Date,
            preferredTime = model.PreferredTime,
            problem = model.Problem
        });

        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Failed to submit appointment request.");
            await LoadPublicDoctorsAsync();
            return View(model);
        }

        TempData["SuccessMessage"] = error ?? "Appointment request submitted successfully. We will contact you to confirm.";
        return RedirectToAction(nameof(Create));
    }

    private async Task LoadPublicDoctorsAsync()
    {
        try
        {
            var page = await _publicDoctorApiClient.SearchAsync(null, null, 1, 50);
            var items = (page?.Items ?? new List<MediConnect.UI.Models.PublicDoctorVM>())
                .Select(d => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                {
                    Value = d.DoctorId.ToString(),
                    Text = string.IsNullOrWhiteSpace(d.PrimarySpecialty) ? d.FullName : $"{d.FullName} ({d.PrimarySpecialty})"
                }).ToList();
            ViewBag.PublicDoctors = items;
        }
        catch
        {
            ViewBag.PublicDoctors = new List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>();
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(long id, string status, string? notes)
    {
        var auth = EnsureAuthenticated();
        if (auth != null) return auth;

        var token = _userSession.GetAccessToken();
        var (ok, error) = await _appointmentApiClient.UpdateStatusAsync(id, status, notes, token);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok ? "Appointment status updated." : (error ?? "Failed to update status.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task LoadDoctorsAsync()
    {
        var token = _userSession.GetAccessToken();
        var (ok, doctors, _) = await _doctorApiClient.GetAllAsync(token);
        var items = (ok && doctors != null ? doctors : new List<MediConnect.UI.Models.Doctor.DoctorProfileVM>())
            .Where(d => d.IsActive)
            .Select(d => new SelectListItem
            {
                Value = d.DoctorId.ToString(),
                Text = string.IsNullOrWhiteSpace(d.PrimarySpecialty)
                    ? d.FullName
                    : $"{d.FullName} ({d.PrimarySpecialty})"
            })
            .ToList();
        ViewBag.Doctors = items;
    }
}
