using System.Text.RegularExpressions;

namespace ESP32Factory.Core.Services;

public static class DeviceOutputParser
{
    public static string? ParseChip(string output)
    {
        var normalized = output.ToUpperInvariant();
        if (normalized.Contains("ESP32-S3")) return "esp32s3";
        if (normalized.Contains("ESP32-C3")) return "esp32c3";
        if (normalized.Contains("ESP32")) return "esp32";
        return null;
    }

    public static int? ParseFlashSize(string output)
    {
        var match = Regex.Match(output, @"Detected flash size:\\s*(\\d+)\\s*MB", RegexOptions.IgnoreCase);
        if (!match.Success)
            match = Regex.Match(output, @"Flash size:\\s*(\\d+)\\s*MB", RegexOptions.IgnoreCase);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var size))
            return null;
        return size is 4 or 8 or 16 ? size : null;
    }
}
