using System.Globalization;
using System.IO.Compression;
using System.Text;
using MediConnect.UI.Models.Appointment;

namespace MediConnect.UI.Services;

/// <summary>
/// Builds self-contained Excel (.xlsx) and PDF exports for the filtered appointment list
/// without adding any third-party NuGet dependencies.
/// </summary>
public static class AppointmentExportBuilder
{
    private static readonly string[] Headers =
    {
        "No.", "Date", "Time", "Doctor", "Patient", "Phone Number", "Chamber", "Status"
    };

    public static byte[] BuildExcel(IReadOnlyList<AppointmentVM> appointments, string filterLabel)
    {
        var rows = appointments ?? Array.Empty<AppointmentVM>();
        var generatedAt = BangladeshTime.Now.ToString("dd MMM yyyy, hh:mm tt", CultureInfo.InvariantCulture);
        var sheetXml = BuildWorksheetXml(rows, filterLabel, generatedAt);

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(zip, "[Content_Types].xml", ContentTypesXml);
            AddEntry(zip, "_rels/.rels", RootRelsXml);
            AddEntry(zip, "xl/workbook.xml", WorkbookXml);
            AddEntry(zip, "xl/_rels/workbook.xml.rels", WorkbookRelsXml);
            AddEntry(zip, "xl/styles.xml", StylesXml);
            AddEntry(zip, "xl/worksheets/sheet1.xml", sheetXml);
        }
        return ms.ToArray();
    }

    public static byte[] BuildPdf(IReadOnlyList<AppointmentVM> appointments, string filterLabel)
    {
        var rows = appointments ?? Array.Empty<AppointmentVM>();
        const double pageHeight = 595;
        const double marginX = 28;
        const double tableWidth = 786;
        const double tableTop = 525;
        const double headerHeight = 22;
        const double rowHeight = 20;
        const double footerY = 24;
        const int rowsPerPage = 23;

        var colWidths = new[] { 112.0, 62.0, 42.0, 140.0, 140.0, 100.0, 120.0, 70.0 };
        var totalPages = Math.Max(1, (int)Math.Ceiling(rows.Count / (double)rowsPerPage));
        var generatedAt = BangladeshTime.Now.ToString("dd MMM yyyy, hh:mm tt", CultureInfo.InvariantCulture);
        var pageStreams = new List<byte[]>();

        for (var page = 0; page < totalPages; page++)
        {
            var sb = new StringBuilder();

            // Title and filter summary
            sb.Append("BT /F2 15 Tf 0.12 0.16 0.22 rg 1 0 0 1 ")
              .Append(Fmt(marginX)).Append(' ').Append(Fmt(pageHeight - 32))
              .Append(" Tm (").Append(EscapePdf("MediConnect - Appointments")).Append(") Tj ET\n");

            var subtitle = $"Filter: {filterLabel} | Total: {rows.Count} | Generated: {generatedAt}";
            sb.Append("BT /F1 9 Tf 0.35 0.40 0.48 rg 1 0 0 1 ")
              .Append(Fmt(marginX)).Append(' ').Append(Fmt(pageHeight - 50))
              .Append(" Tm (").Append(EscapePdf(subtitle)).Append(") Tj ET\n");

            var headerBottom = tableTop - headerHeight;

            // Header background
            sb.Append("0.93 0.95 0.98 rg ")
              .Append(Fmt(marginX)).Append(' ').Append(Fmt(headerBottom)).Append(' ')
              .Append(Fmt(tableWidth)).Append(' ').Append(Fmt(headerHeight)).Append(" re f\n");

            // Header text
            var x = marginX;
            for (var c = 0; c < Headers.Length; c++)
            {
                var text = FitText(Headers[c], colWidths[c] - 8, 8.5);
                sb.Append("BT /F2 8.5 Tf 0.12 0.16 0.22 rg 1 0 0 1 ")
                  .Append(Fmt(x + 4)).Append(' ').Append(Fmt(tableTop - 15))
                  .Append(" Tm (").Append(EscapePdf(text)).Append(") Tj ET\n");
                x += colWidths[c];
            }

            var start = page * rowsPerPage;
            var count = Math.Min(rowsPerPage, rows.Count - start);

            for (var r = 0; r < count; r++)
            {
                var a = rows[start + r];
                var values = new[]
                {
                    a.AppointmentNo ?? string.Empty,
                    a.AppointmentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    a.AppointmentTime.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
                    a.DoctorName ?? $"#{a.DoctorId}",
                    a.PatientName ?? $"#{a.PatientId}",
                    a.PatientPhone ?? "-",
                    a.ChamberName ?? $"#{a.ChamberId}",
                    a.AppointmentStatus ?? string.Empty
                };

                var rowTop = headerBottom - r * rowHeight;
                var baseline = rowTop - 14;
                x = marginX;
                for (var c = 0; c < values.Length; c++)
                {
                    var text = FitText(values[c], colWidths[c] - 8, 8.0);
                    sb.Append("BT /F1 8 Tf 0.12 0.16 0.22 rg 1 0 0 1 ")
                      .Append(Fmt(x + 4)).Append(' ').Append(Fmt(baseline))
                      .Append(" Tm (").Append(EscapePdf(text)).Append(") Tj ET\n");
                    x += colWidths[c];
                }
            }

            if (rows.Count == 0)
            {
                sb.Append("BT /F1 10 Tf 0.35 0.40 0.48 rg 1 0 0 1 ")
                  .Append(Fmt(marginX + 20)).Append(' ').Append(Fmt(headerBottom - 28))
                  .Append(" Tm (").Append(EscapePdf("No appointments found for this filter.")).Append(") Tj ET\n");
            }

            // Table grid lines
            var tableBottom = headerBottom - count * rowHeight;
            sb.Append("0.80 0.84 0.89 RG 0.5 w\n");

            sb.Append(Fmt(marginX)).Append(' ').Append(Fmt(tableTop)).Append(" m ")
              .Append(Fmt(marginX + tableWidth)).Append(' ').Append(Fmt(tableTop)).Append(" l S\n");
            sb.Append(Fmt(marginX)).Append(' ').Append(Fmt(headerBottom)).Append(" m ")
              .Append(Fmt(marginX + tableWidth)).Append(' ').Append(Fmt(headerBottom)).Append(" l S\n");

            for (var r = 0; r < count; r++)
            {
                var y = headerBottom - (r + 1) * rowHeight;
                sb.Append(Fmt(marginX)).Append(' ').Append(Fmt(y)).Append(" m ")
                  .Append(Fmt(marginX + tableWidth)).Append(' ').Append(Fmt(y)).Append(" l S\n");
            }

            x = marginX;
            for (var c = 0; c <= Headers.Length; c++)
            {
                sb.Append(Fmt(x)).Append(' ').Append(Fmt(tableTop)).Append(" m ")
                  .Append(Fmt(x)).Append(' ').Append(Fmt(tableBottom)).Append(" l S\n");
                if (c < Headers.Length) x += colWidths[c];
            }

            // Footer
            sb.Append("BT /F1 8 Tf 0.45 0.50 0.58 rg 1 0 0 1 ")
              .Append(Fmt(marginX)).Append(' ').Append(Fmt(footerY))
              .Append(" Tm (Page ").Append(page + 1).Append(" of ").Append(totalPages).Append(") Tj ET\n");

            pageStreams.Add(Encoding.Latin1.GetBytes(sb.ToString()));
        }

        using var ms = new MemoryStream();
        var offsets = new Dictionary<int, long>();

        void WriteRaw(string value)
        {
            var bytes = Encoding.Latin1.GetBytes(value);
            ms.Write(bytes, 0, bytes.Length);
        }

        void WriteObject(int id, string body)
        {
            offsets[id] = ms.Position;
            WriteRaw($"{id} 0 obj\n{body}\nendobj\n");
        }

        void WriteStreamObject(int id, byte[] data)
        {
            offsets[id] = ms.Position;
            WriteRaw($"{id} 0 obj\n<< /Length {data.Length} >>\nstream\n");
            ms.Write(data, 0, data.Length);
            WriteRaw("\nendstream\nendobj\n");
        }

        WriteRaw("%PDF-1.4\n");
        ms.Write(new byte[] { 0x25, 0xE2, 0xE3, 0xCF, 0xD3, 0x0A }, 0, 6);

        var pageIds = new List<int>();
        for (var i = 0; i < totalPages; i++) pageIds.Add(5 + i * 2);
        var kids = string.Join(" ", pageIds.Select(id => $"{id} 0 R"));

        WriteObject(1, "<< /Type /Catalog /Pages 2 0 R >>");
        WriteObject(2, $"<< /Type /Pages /Kids [{kids}] /Count {totalPages} >>");
        WriteObject(3, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        WriteObject(4, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");

        for (var i = 0; i < totalPages; i++)
        {
            var pageId = 5 + i * 2;
            var contentId = pageId + 1;
            WriteObject(pageId, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentId} 0 R >>");
            WriteStreamObject(contentId, pageStreams[i]);
        }

        var xrefOffset = ms.Position;
        var objectCount = 4 + totalPages * 2;
        WriteRaw($"xref\n0 {objectCount + 1}\n");
        WriteRaw("0000000000 65535 f \n");
        for (var id = 1; id <= objectCount; id++)
        {
            WriteRaw($"{offsets[id]:D10} 00000 n \n");
        }
        WriteRaw($"trailer\n<< /Size {objectCount + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");

        return ms.ToArray();
    }

    private static void AddEntry(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        var bytes = new UTF8Encoding(false).GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static string BuildWorksheetXml(IReadOnlyList<AppointmentVM> rows, string filterLabel, string generatedAt)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");

        var lastRow = Math.Max(3, 3 + rows.Count);
        sb.Append($"<dimension ref=\"A1:H{lastRow}\"/>");
        sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"3\" topLeftCell=\"A4\" activePane=\"bottomLeft\" state=\"frozen\"/><selection pane=\"bottomLeft\" activeCell=\"A4\" sqref=\"A4\"/></sheetView></sheetViews>");
        sb.Append("<sheetFormatPr defaultRowHeight=\"18\"/>");
        sb.Append("<cols>");
        sb.Append("<col min=\"1\" max=\"1\" width=\"24\" customWidth=\"1\"/>");
        sb.Append("<col min=\"2\" max=\"2\" width=\"12\" customWidth=\"1\"/>");
        sb.Append("<col min=\"3\" max=\"3\" width=\"9\" customWidth=\"1\"/>");
        sb.Append("<col min=\"4\" max=\"4\" width=\"24\" customWidth=\"1\"/>");
        sb.Append("<col min=\"5\" max=\"5\" width=\"24\" customWidth=\"1\"/>");
        sb.Append("<col min=\"6\" max=\"6\" width=\"18\" customWidth=\"1\"/>");
        sb.Append("<col min=\"7\" max=\"7\" width=\"22\" customWidth=\"1\"/>");
        sb.Append("<col min=\"8\" max=\"8\" width=\"13\" customWidth=\"1\"/>");
        sb.Append("</cols>");
        sb.Append("<sheetData>");

        sb.Append("<row r=\"1\" ht=\"24\" customHeight=\"1\">");
        sb.Append("<c r=\"A1\" t=\"inlineStr\" s=\"1\"><is><t xml:space=\"preserve\">MediConnect - Appointments</t></is></c>");
        sb.Append("</row>");

        sb.Append("<row r=\"2\" ht=\"18\" customHeight=\"1\">");
        sb.Append("<c r=\"A2\" t=\"inlineStr\" s=\"2\"><is><t xml:space=\"preserve\">")
          .Append(XmlEscape($"Filter: {filterLabel} | Total: {rows.Count} | Generated: {generatedAt}"))
          .Append("</t></is></c>");
        sb.Append("</row>");

        sb.Append("<row r=\"3\" ht=\"22\" customHeight=\"1\">");
        for (var i = 0; i < Headers.Length; i++)
        {
            sb.Append("<c r=\"").Append(ColumnLetter(i + 1)).Append("3\" t=\"inlineStr\" s=\"3\"><is><t xml:space=\"preserve\">")
              .Append(XmlEscape(Headers[i]))
              .Append("</t></is></c>");
        }
        sb.Append("</row>");

        for (var r = 0; r < rows.Count; r++)
        {
            var a = rows[r];
            var rowNum = r + 4;
            var values = new[]
            {
                a.AppointmentNo ?? string.Empty,
                a.AppointmentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                a.AppointmentTime.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
                a.DoctorName ?? $"#{a.DoctorId}",
                a.PatientName ?? $"#{a.PatientId}",
                a.PatientPhone ?? "-",
                a.ChamberName ?? $"#{a.ChamberId}",
                a.AppointmentStatus ?? string.Empty
            };

            sb.Append("<row r=\"").Append(rowNum).Append("\">");
            for (var c = 0; c < values.Length; c++)
            {
                sb.Append("<c r=\"").Append(ColumnLetter(c + 1)).Append(rowNum)
                  .Append("\" t=\"inlineStr\" s=\"4\"><is><t xml:space=\"preserve\">")
                  .Append(XmlEscape(values[c]))
                  .Append("</t></is></c>");
            }
            sb.Append("</row>");
        }

        sb.Append("</sheetData>");
        sb.Append($"<autoFilter ref=\"A3:H{lastRow}\"/>");
        sb.Append("<mergeCells count=\"2\"><mergeCell ref=\"A1:H1\"/><mergeCell ref=\"A2:H2\"/></mergeCells>");
        sb.Append("<pageMargins left=\"0.4\" right=\"0.4\" top=\"0.5\" bottom=\"0.5\" header=\"0.2\" footer=\"0.2\"/>");
        sb.Append("<pageSetup orientation=\"landscape\" paperSize=\"9\" fitToWidth=\"1\" fitToHeight=\"0\"/>");
        sb.Append("</worksheet>");
        return sb.ToString();
    }

    private static string ColumnLetter(int column)
    {
        var result = string.Empty;
        while (column > 0)
        {
            column--;
            result = (char)('A' + column % 26) + result;
            column /= 26;
        }
        return result;
    }

    private static string XmlEscape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                case '\'': sb.Append("&apos;"); break;
                default:
                    if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20) sb.Append(ch);
                    break;
            }
        }
        return sb.ToString();
    }

    private static string FitText(string? value, double width, double fontSize)
    {
        var text = (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
        if (text.Length == 0) return "-";
        var maxChars = Math.Max(1, (int)Math.Floor(width / (fontSize * 0.52)));
        if (text.Length <= maxChars) return text;
        if (maxChars <= 3) return text.Substring(0, maxChars);
        return text.Substring(0, maxChars - 3) + "...";
    }

    private static string EscapePdf(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var sb = new StringBuilder(value.Length + 8);
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '\\': sb.Append("\\\\"); break;
                case '(': sb.Append("\\("); break;
                case ')': sb.Append("\\)"); break;
                case '\r':
                case '\n':
                case '\t': sb.Append(' '); break;
                default:
                    if (ch >= 0x20) sb.Append(ch);
                    break;
            }
        }
        return sb.ToString();
    }

    private static string Fmt(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private const string ContentTypesXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
        "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
        "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
        "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
        "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
        "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
        "</Types>";

    private const string RootRelsXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
        "</Relationships>";

    private const string WorkbookXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
        "<sheets><sheet name=\"Appointments\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
        "</workbook>";

    private const string WorkbookRelsXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
        "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
        "</Relationships>";

    private const string StylesXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
        "<fonts count=\"3\">" +
        "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"14\"/><color rgb=\"FF1F2937\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font>" +
        "</fonts>" +
        "<fills count=\"3\">" +
        "<fill><patternFill patternType=\"none\"/></fill>" +
        "<fill><patternFill patternType=\"gray125\"/></fill>" +
        "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF2563EB\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
        "</fills>" +
        "<borders count=\"2\">" +
        "<border><left/><right/><top/><bottom/><diagonal/></border>" +
        "<border><left style=\"thin\"><color rgb=\"FFD1D5DB\"/></left><right style=\"thin\"><color rgb=\"FFD1D5DB\"/></right><top style=\"thin\"><color rgb=\"FFD1D5DB\"/></top><bottom style=\"thin\"><color rgb=\"FFD1D5DB\"/></bottom><diagonal/></border>" +
        "</borders>" +
        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
        "<cellXfs count=\"5\">" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyAlignment=\"1\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyAlignment=\"1\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\"><alignment vertical=\"center\" wrapText=\"1\"/></xf>" +
        "</cellXfs>" +
        "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
        "</styleSheet>";
}
