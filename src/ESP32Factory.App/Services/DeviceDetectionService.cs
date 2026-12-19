using System.Text.RegularExpressions;
using ESP32Factory.Core.Models;

namespace ESP32Factory.App.Services;

public sealed record DetectedDevice(string Chip, string BoardId, int? FlashSizeMb, string RawChipInfo, string RawFlashInfo)
{
    public string Summary => FlashSizeMb is int size
        ? $"{Chip}, Flash {size} MB"
        : $"{Chip}, объём Flash не определён";
}

public sealed class DeviceDetectionService(ExternalProcessRunner runner)
{
    public async Task<DetectedDevice> DetectAsync(
        string esptoolPath, string port, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(port))
            throw new ArgumentException("Сначала выберите COM-порт.", nameof(port));
        if (!File.Exists(esptoolPath))
            throw new FileNotFoundException("Не найден esptool.", esptoolPath);

        progress?.Report($"Определение микроконтроллера на {port}...");
        var chipCommand = CreateCommand(esptoolPath, port, "chip_id");
        var chipResult = await runner.RunAsync(chipCommand, progress, cancellationToken);
        var chipText = chipResult.StandardOutput + Environment.NewLine + chipResult.StandardError;
        if (!chipResult.Succeeded)
            throw new InvalidOperationException(FormatConnectionError(port, chipResult, "определения микроконтроллера"));

        var chip = ParseChip(chipText);
        if (chip is null)
            throw new InvalidOperationException("esptool подключился, но не распознал семейство ESP32. Переведите плату в режим загрузчика кнопкой BOOT и повторите подключение.");

        progress?.Report("Микроконтроллер определён. Чтение идентификатора Flash...");
        var flashCommand = CreateCommand(esptoolPath, port, "flash_id");
        var flashResult = await runner.RunAsync(flashCommand, progress, cancellationToken);
        var flashText = flashResult.StandardOutput + Environment.NewLine + flashResult.StandardError;
        if (!flashResult.Succeeded)
            throw new InvalidOperationException(FormatConnectionError(port, flashResult, "определения Flash"));

        return new DetectedDevice(chip, ToBoardId(chip), ParseFlashSize(flashText), chipText, flashText);
    }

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
        var match = Regex.Match(output, @"Detected flash size:\s*(\d+)\s*MB", RegexOptions.IgnoreCase);
        if (!match.Success)
            match = Regex.Match(output, @"Flash size:\s*(\d+)\s*MB", RegexOptions.IgnoreCase);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var size))
            return null;
        return size is 4 or 8 or 16 ? size : null;
    }

    private static string ToBoardId(string chip) => chip switch
    {
        "esp32s3" => "esp32s3",
        "esp32c3" => "esp32c3",
        _ => "esp32"
    };

    private static ExternalCommand CreateCommand(string executable, string port, string operation) =>
        new(Path.GetFullPath(executable),
            ["--chip", "auto", "--port", port, "--baud", "115200", operation],
            Environment.CurrentDirectory);

    private static string FormatConnectionError(string port, ProcessRunResult result, string operation)
    {
        var details = string.Join(Environment.NewLine,
            new[] { result.StandardError, result.StandardOutput }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return $"Не удалось выполнить {operation} через {port}. Проверьте кабель передачи данных, драйвер и занятость COM-порта. " +
               $"Если плата не входит в загрузчик автоматически, удерживайте BOOT, кратко нажмите RESET, отпустите RESET и затем BOOT.\n{details}";
    }
}
