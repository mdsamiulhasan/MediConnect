using System.IO;
using System.IO.Compression;
using Microsoft.Extensions.Logging;

namespace MediConnect.API.Services.Content;

/// <summary>
/// Validates file content by inspecting magic bytes (file signatures) rather than
/// trusting the client-supplied file name extension or the browser MIME type.
/// </summary>
public class FileMagicValidator
{
    private readonly ILogger<FileMagicValidator> _logger;

    public FileMagicValidator(ILogger<FileMagicValidator> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Reads the first bytes of the stream and determines the canonical MIME type
    /// based on the file signature. Returns null when the signature is unknown,
    /// unsupported, or does not match the expected extension/declared MIME.
    /// </summary>
    public string? Validate(Stream stream, string extension, string? declaredMime)
    {
        if (stream == null || !stream.CanRead)
        {
            _logger.LogWarning("FileMagicValidator: stream is not readable.");
            return null;
        }

        var originalPosition = stream.Position;
        try
        {
            // EBML's DocType may follow other header elements. A bounded prefix lets
            // us parse the complete EBML header without loading the media payload.
            var header = new byte[4096];
            var count = 0;
            while (count < header.Length)
            {
                var read = stream.Read(header, count, header.Length - count);
                if (read == 0) break;
                count += read;
            }
            var sig = new ReadOnlySpan<byte>(header, 0, count);

            var detected = Detect(sig);

            if (detected == "application/zip")
            {
                if (!IsValidOfficeArchive(stream, extension))
                {
                    stream.Position = originalPosition;
                    return null;
                }
                detected = extension.ToLowerInvariant() switch
                {
                    ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                    _ => detected
                };
            }

            // Always reset the stream so callers can re-read from the start.
            stream.Position = originalPosition;

            if (detected == null)
            {
                _logger.LogWarning("FileMagicValidator: unrecognized file signature. extension={Extension}, declaredMime={DeclaredMime}", extension, declaredMime);
                return null;
            }

            if (!IsCompatibleWithExtension(detected, extension))
            {
                _logger.LogWarning("FileMagicValidator: signature/extension mismatch. detected={Detected}, extension={Extension}", detected, extension);
                return null;
            }

            if (!string.IsNullOrWhiteSpace(declaredMime) && !IsCompatibleWithDeclaredMime(detected, declaredMime))
            {
                _logger.LogWarning("FileMagicValidator: signature/MIME mismatch. detected={Detected}, declaredMime={DeclaredMime}", detected, declaredMime);
                return null;
            }

            return detected;
        }
        catch (Exception ex)
        {
            try { stream.Position = originalPosition; } catch { }
            _logger.LogError(ex, "File magic-byte validation failed.");
            return null;
        }
    }

    private static bool IsValidOfficeArchive(Stream stream, string extension)
    {
        if (!stream.CanSeek) return false;
        try
        {
            stream.Position = 0;
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var entries = archive.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!entries.Contains("[Content_Types].xml")) return false;
            return extension.ToLowerInvariant() switch
            {
                ".docx" => entries.Contains("word/document.xml"),
                ".xlsx" => entries.Contains("xl/workbook.xml"),
                ".pptx" => entries.Contains("ppt/presentation.xml"),
                _ => false
            };
        }
        catch (InvalidDataException)
        {
            return false;
        }
        finally
        {
            stream.Position = 0;
        }
    }

    private static string? Detect(ReadOnlySpan<byte> sig)
    {
        if (sig.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return "image/jpeg";
        if (sig.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (sig.StartsWith(new byte[] { 0x47, 0x49, 0x46, 0x38 })) return "image/gif";
        if (sig.Length >= 12 &&
            sig.StartsWith(new byte[] { 0x52, 0x49, 0x46, 0x46 }) &&
            sig.Slice(8, 4).SequenceEqual(new byte[] { 0x57, 0x45, 0x42, 0x50 })) return "image/webp";
        if (sig.StartsWith(new byte[] { 0x25, 0x50, 0x44, 0x46 })) return "application/pdf";
        if (sig.Length >= 12 &&
            sig.StartsWith(new byte[] { 0x52, 0x49, 0x46, 0x46 }) &&
            sig.Slice(8, 4).SequenceEqual(new byte[] { 0x57, 0x41, 0x56, 0x45 })) return "audio/wav";
        if (sig.StartsWith(new byte[] { 0x4F, 0x67, 0x67, 0x53 })) return "application/ogg";
        if (sig.StartsWith(new byte[] { 0x49, 0x44, 0x33 })) return "audio/mpeg";
        if (sig.Length >= 2 && sig[0] == 0xFF && (sig[1] & 0xE0) == 0xE0) return "audio/mpeg";
        if (sig.Length >= 12 && sig[4..8].SequenceEqual(new byte[] { 0x66, 0x74, 0x79, 0x70 }))
        {
            var brand = sig.Slice(8, 4);
            if (brand.SequenceEqual(new byte[] { 0x69, 0x73, 0x6F, 0x6D }) ||
                brand.SequenceEqual(new byte[] { 0x61, 0x76, 0x63, 0x31 }) ||
                brand.SequenceEqual(new byte[] { 0x6D, 0x70, 0x34, 0x31 }) ||
                brand.SequenceEqual(new byte[] { 0x6D, 0x70, 0x34, 0x32 }) ||
                brand.SequenceEqual(new byte[] { 0x6D, 0x70, 0x34, 0x33 }) ||
                brand.SequenceEqual(new byte[] { 0x6D, 0x70, 0x34, 0x35 }) ||
                brand.SequenceEqual(new byte[] { 0x6D, 0x70, 0x34, 0x36 }))
                return "video/mp4";
            if (brand.SequenceEqual(new byte[] { 0x71, 0x74, 0x20, 0x20 })) return "video/quicktime";
        }
        if (IsWebMEbml(sig)) return "video/webm";
        if (sig.StartsWith(new byte[] { 0x50, 0x4B })) return "application/zip";
        if (sig.StartsWith(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 })) return "application/vnd.ms-office";
        return null;
    }

    private static bool IsWebMEbml(ReadOnlySpan<byte> sig)
    {
        ReadOnlySpan<byte> ebmlId = new byte[] { 0x1A, 0x45, 0xDF, 0xA3 };
        if (!sig.StartsWith(ebmlId)) return false;
        var offset = ebmlId.Length;
        if (!TryReadVint(sig, ref offset, removeMarker: true, out var headerLength)
            || headerLength < 1 || headerLength > 4096 || headerLength > (ulong)(sig.Length - offset))
            return false;

        var headerEnd = offset + (int)headerLength;
        var hasDocType = false;
        var hasEbmlVersion = false;
        while (offset < headerEnd)
        {
            if (!TryReadVint(sig[..headerEnd], ref offset, removeMarker: false, out var elementId)
                || !TryReadVint(sig[..headerEnd], ref offset, removeMarker: true, out var elementLength)
                || elementLength > (ulong)(headerEnd - offset)) return false;
            var value = sig.Slice(offset, (int)elementLength);
            if (elementId == 0x4282) // DocType
            {
                if (hasDocType || !value.SequenceEqual("webm"u8)) return false;
                hasDocType = true;
            }
            else if (elementId == 0x4286) // EBMLVersion
            {
                if (value.Length != 1 || value[0] != 1) return false;
                hasEbmlVersion = true;
            }
            offset += (int)elementLength;
        }
        return offset == headerEnd && hasDocType && hasEbmlVersion;
    }

    private static bool TryReadVint(ReadOnlySpan<byte> data, ref int offset, bool removeMarker, out ulong value)
    {
        value = 0;
        if (offset >= data.Length || data[offset] == 0) return false;
        var first = data[offset];
        var length = 1;
        for (var mask = 0x80; (first & mask) == 0; mask >>= 1) length++;
        if (length > 8 || offset + length > data.Length) return false;
        value = removeMarker ? (ulong)(first & (0xFF >> length)) : first;
        for (var i = 1; i < length; i++) value = (value << 8) | data[offset + i];
        offset += length;
        return true;
    }
    private static bool IsCompatibleWithExtension(string mime, string extension)
    {
        var ext = (extension ?? string.Empty).ToLowerInvariant();
        return mime switch
        {
            "image/jpeg" => ext is ".jpg" or ".jpeg",
            "image/png" => ext == ".png",
            "image/gif" => ext == ".gif",
            "image/webp" => ext == ".webp",
            "application/pdf" => ext == ".pdf",
            "audio/wav" => ext == ".wav",
            "application/ogg" => ext == ".ogg",
            "audio/mpeg" => ext == ".mp3",
            "video/mp4" => ext is ".mp4" or ".m4v",
            "video/quicktime" => ext == ".mov",
            "video/webm" => ext == ".webm",
            "application/zip" => ext is ".docx" or ".xlsx" or ".pptx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ext == ".docx",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ext == ".xlsx",
            "application/vnd.openxmlformats-officedocument.presentationml.presentation" => ext == ".pptx",
            "application/vnd.ms-office" => ext is ".doc" or ".xls" or ".ppt",
            _ => false
        };
    }

    private static bool IsCompatibleWithDeclaredMime(string detected, string? declaredMime)
    {
        if (string.IsNullOrWhiteSpace(declaredMime)) return true;
        var declared = declaredMime.Split(';')[0].Trim().ToLowerInvariant();
        var groups = new[]
        {
            new[] { "image/jpeg" },
            new[] { "image/png" },
            new[] { "image/gif" },
            new[] { "image/webp" },
            new[] { "application/pdf" },
            new[] { "audio/wav", "audio/x-wav" },
            new[] { "application/ogg", "audio/ogg", "video/ogg" },
            new[] { "audio/mpeg" },
            new[] { "audio/x-m4a", "audio/mp4", "video/mp4" },
            new[] { "video/quicktime" },
            new[] { "video/webm" },
            new[] { "application/zip", "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    "application/vnd.openxmlformats-officedocument.presentationml.presentation" },
            new[] { "application/vnd.ms-office", "application/msword",
                    "application/vnd.ms-excel", "application/vnd.ms-powerpoint" }
        };
        return groups.Any(g => g.Contains(detected) && g.Contains(declared));
    }
}
