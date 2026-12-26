namespace MediConnect.API.Services.Reports;
public static class CsvEscaper
{
    public static string Escape(string value)
    {
        var first=value.AsSpan().TrimStart();
        if (!first.IsEmpty && first[0] is '=' or '+' or '-' or '@') value="'"+value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
