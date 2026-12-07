namespace MediConnect.API.Services.Reports;
public static class ReportDateRange
{
    public static bool TryResolve(DateOnly today, string? preset, DateOnly? from, DateOnly? to, out DateOnly start, out DateOnly end)
    {
        end=today; start=today.AddDays(-29);
        var mode=(preset ?? (from.HasValue || to.HasValue ? "custom" : "last30")).Trim().ToLowerInvariant();
        if(mode!="custom" && (from.HasValue||to.HasValue))return false;
        switch (mode)
        {
            case "today": start=end=today; break;
            case "yesterday": start=end=today.AddDays(-1); break;
            case "last7": start=today.AddDays(-6); break;
            case "last30": start=today.AddDays(-29); break;
            case "thismonth": start=new DateOnly(today.Year,today.Month,1); break;
            case "previousmonth": var previous=today.AddMonths(-1); start=new DateOnly(previous.Year,previous.Month,1); end=new DateOnly(today.Year,today.Month,1).AddDays(-1); break;
            case "thisyear": start=new DateOnly(today.Year,1,1); break;
            case "custom": if (!from.HasValue || !to.HasValue) return false; start=from.Value; end=to.Value; break;
            default: return false;
        }
        return start<=end && end<=today && end.DayNumber-start.DayNumber<=365;
    }
}
