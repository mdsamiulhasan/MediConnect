using MediConnect.API.Filters;
using MediConnect.API.Services.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text;
using MediConnect.API.ViewModels.Dashboard;
using MediConnect.API.Services.Reports;
using MediConnect.API.ViewModels.Reports;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
[RequirePermission("REPORTS.VIEW")]
[RequireMenuPermission("VIEW", "REPORTS")]
public sealed class ReportsController : ControllerBase
{
    private readonly DashboardService _reports;
    private readonly DetailedReportsService _detailedReports;
    public ReportsController(DashboardService reports, DetailedReportsService detailedReports) { _reports = reports; _detailedReports=detailedReports; }

    [HttpGet("overview")]
    public async Task<IActionResult> Overview([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? preset)
    {
        if (!ReportDateRange.TryResolve(DateOnly.FromDateTime(DateTime.UtcNow), preset, from, to, out var start, out var end))
            return BadRequest(new { message = "Invalid report preset or date range. Custom ranges must be complete, not future dated, and no longer than 366 days." });
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(id, out var userId) || userId <= 0) return Unauthorized();
        try { return Ok(await _reports.GetOverviewAsync(userId, start, end)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("details")]
    public async Task<IActionResult> Details([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? preset, [FromQuery] int page=1, [FromQuery] int pageSize=50)
    {
        if (page<1 || pageSize is <1 or >100 || page>int.MaxValue/pageSize+1) return BadRequest(new { message="Invalid pagination parameters." });
        if (!ReportDateRange.TryResolve(DateOnly.FromDateTime(DateTime.UtcNow),preset,from,to,out var start,out var end)) return BadRequest(new { message="Invalid report date range." });
        var claim=User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim,out var userId)||userId<=0)return Unauthorized();
        try { return Ok(await _detailedReports.GetAsync(userId,start,end,page,pageSize)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("overview.csv")]
    [RequirePermission("REPORTS.EXPORT")]
    [RequireMenuPermission("VIEW", "REPORTS")]
    public async Task<IActionResult> Csv([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? preset)
    {
        var result = await Overview(from, to, preset);
        if (result is not OkObjectResult ok) return result;
        var data = (DashboardOverviewVM)ok.Value!;
        var sb = new StringBuilder("Report,Metric,Value\r\n");
        void Row(string section, string label, object value) => sb.Append(CsvEscaper.Escape(section)).Append(',').Append(CsvEscaper.Escape(label)).Append(',').Append(CsvEscaper.Escape(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "")).Append("\r\n");
        Row("Report", "Generated at UTC", data.GeneratedAtUtc.ToString("O")); Row("Report", "Date from", data.DateFrom.ToString("yyyy-MM-dd")); Row("Report", "Date to", data.DateTo.ToString("yyyy-MM-dd"));
        Row("Users", "Total", data.Users.TotalUsers); Row("Users", "Active", data.Users.ActiveUsers); Row("Users", "Inactive", data.Users.InactiveUsers);
        Row("Doctors", "Total profiles", data.Doctors.TotalDoctorProfiles); Row("Doctors", "Active", data.Doctors.ActiveDoctors); Row("Doctors", "Inactive", data.Doctors.InactiveDoctors);
        Row("Patients", "Total", data.Patients.TotalPatients); Row("Patients", "Active", data.Patients.ActivePatients); Row("Patients", "Inactive", data.Patients.InactivePatients);
        Row("Appointments", "Total", data.Appointments.TotalAppointments); Row("Appointments", "Pending", data.Appointments.PendingAppointments); Row("Appointments", "Confirmed", data.Appointments.ConfirmedAppointments); Row("Appointments", "Completed", data.Appointments.CompletedAppointments); Row("Appointments", "Cancelled", data.Appointments.CancelledAppointments); Row("Appointments", "NoShow", data.Appointments.NoShowAppointments); Row("Appointments", "Rescheduled", data.Appointments.RescheduledAppointments);
        Row("Contents", "Total", data.Contents.TotalContents); Row("Contents", "Published", data.Contents.PublishedContents); Row("Contents", "Draft", data.Contents.DraftContents); Row("Contents", "Pending", data.Contents.PendingContents); Row("Contents", "Archived", data.Contents.ArchivedContents);
        if (!ReportDateRange.TryResolve(DateOnly.FromDateTime(DateTime.UtcNow),preset,from,to,out var start,out var end)) return BadRequest(new{message="Invalid report date range."});
        var claim=User.FindFirstValue(ClaimTypes.NameIdentifier);
        if(!int.TryParse(claim,out var userId)||userId<=0)return Unauthorized();
        try
        {
            for(var page=1;;page++)
            {
                var detailData=await _detailedReports.GetAsync(userId,start,end,page,500);
                foreach(var row in detailData.DoctorAppointments) Row("Doctor appointments",row.DoctorName,$"Total={row.Total}; Pending={row.Pending}; Confirmed={row.Confirmed}; Completed={row.Completed}; Cancelled={row.Cancelled}; NoShow={row.NoShow}; Rescheduled={row.Rescheduled}");
                foreach(var row in detailData.Specializations) Row("Specializations",row.Specialization,row.DoctorCount);
                foreach(var row in detailData.PatientRegistrations) Row("Patient registrations",row.Date.ToString("yyyy-MM-dd"),row.Registrations);
                foreach(var row in detailData.DailyAppointments) Row("Daily appointments",$"{row.Date:yyyy-MM-dd} {row.Status}",row.Total);
                foreach(var row in detailData.DoctorContents) Row("Doctor contents",row.DoctorName,$"Total={row.Total}; Published={row.Published}; Draft={row.Draft}; Pending={row.Pending}; Archived={row.Archived}");
                foreach(var row in detailData.ContentTypes) Row("Content types",row.Label,row.Total);
                if(detailData.DoctorAppointments.Count<500&&detailData.Specializations.Count<500&&detailData.PatientRegistrations.Count<500&&detailData.DailyAppointments.Count<500&&detailData.DoctorContents.Count<500&&detailData.ContentTypes.Count<500)break;
            }
        }
        catch(UnauthorizedAccessException){return Forbid();}
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(), "text/csv; charset=utf-8", "mediconnect-report.csv");
    }

}
