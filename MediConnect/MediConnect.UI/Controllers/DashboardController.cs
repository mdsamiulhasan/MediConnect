using System.Globalization;
using MediConnect.UI.Models.Dashboard;
using MediConnect.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediConnect.UI.Controllers;

public sealed class DashboardController : Controller
{
    private readonly DashboardApiClient _dashboardApiClient;
    private readonly MenuApiClient _menuApiClient;
    private readonly UserSessionService _userSession;

    public DashboardController(
        DashboardApiClient dashboardApiClient,
        MenuApiClient menuApiClient,
        UserSessionService userSession)
    {
        _dashboardApiClient = dashboardApiClient;
        _menuApiClient = menuApiClient;
        _userSession = userSession;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? period, string? from, string? to)
    {
        if (!_userSession.IsAuthenticated) return RedirectToAction("Login", "Account");
        var token = _userSession.GetAccessToken();
        var (permissionStatus, permissions) = await _menuApiClient.GetMyMenuPermissionsAsync(
            "DASHBOARD", token, HttpContext.RequestAborted);
        if (permissionStatus is MenuApiStatus.Unauthorized or MenuApiStatus.NotAuthenticated)
            return RedirectToAction("Login", "Account");
        if (permissionStatus != MenuApiStatus.Success || permissions?.CanView != true)
            return StatusCode(StatusCodes.Status403Forbidden);

        if (!TryResolveDateRange(period, from, to, out var selectedPeriod, out var dateFrom, out var dateTo, out var error))
            return BadRequest(new { message = error });

        var page = new DashboardPageVM
        {
            Period = selectedPeriod,
            DateFrom = dateFrom,
            DateTo = dateTo
        };

        var result = await _dashboardApiClient.GetOverviewAsync(
            token, dateFrom, dateTo, HttpContext.RequestAborted);
        if (result.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return RedirectToAction("Login", "Account");
        if (result.StatusCode == System.Net.HttpStatusCode.Forbidden)
            return StatusCode(StatusCodes.Status403Forbidden);

        page.Overview = result.Data;
        page.ErrorMessage = result.Error;
        return View(page);
    }

    private static bool TryResolveDateRange(
        string? period,
        string? from,
        string? to,
        out string selectedPeriod,
        out DateOnly dateFrom,
        out DateOnly dateTo,
        out string? error)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        selectedPeriod = string.IsNullOrWhiteSpace(period) ? "thisYear" : period.Trim();
        dateTo = today;
        error = null;

        switch (selectedPeriod.ToLowerInvariant())
        {
            case "today":
                dateFrom = today;
                selectedPeriod = "today";
                break;
            case "last7":
                dateFrom = today.AddDays(-6);
                selectedPeriod = "last7";
                break;
            case "last30":
                dateFrom = today.AddDays(-29);
                selectedPeriod = "last30";
                break;
            case "thismonth":
                dateFrom = new DateOnly(today.Year, today.Month, 1);
                selectedPeriod = "thisMonth";
                break;
            case "thisyear":
                dateFrom = new DateOnly(today.Year, 1, 1);
                selectedPeriod = "thisYear";
                break;
            case "custom":
                selectedPeriod = "custom";
                if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dateFrom)
                    || !DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dateTo))
                {
                    error = "Choose a valid start and end date in YYYY-MM-DD format.";
                    return false;
                }
                break;
            default:
                dateFrom = new DateOnly(today.Year, 1, 1);
                selectedPeriod = "thisYear";
                break;
        }

        if (dateFrom > dateTo)
        {
            error = "The start date must be on or before the end date.";
            return false;
        }
        if (dateTo > today)
        {
            error = "Dashboard date ranges cannot end in the future.";
            return false;
        }
        if (dateTo.DayNumber - dateFrom.DayNumber > 365)
        {
            error = "Dashboard date ranges cannot exceed 366 days.";
            return false;
        }
        return true;
    }
}
