namespace MediConnect.API.Services.Appointment;

/// <summary>
/// Provides current date/time in Bangladesh (Asia/Dhaka, UTC+06:00, no DST).
/// Falls back to the Windows time-zone id or a fixed +06:00 offset when the
/// IANA id is unavailable on the host.
/// </summary>
public static class BangladeshTime
{
    private static readonly TimeZoneInfo DhakaTimeZone = ResolveTimeZone();

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DhakaTimeZone);

    public static DateTime Today => Now.Date;

    private static TimeZoneInfo ResolveTimeZone()
    {
        foreach (var id in new[] { "Asia/Dhaka", "Bangladesh Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            "Asia/Dhaka",
            TimeSpan.FromHours(6),
            "Bangladesh Standard Time",
            "Bangladesh Standard Time");
    }
}
