using System.IO;
using ESP32Factory.Core.Models;
using ESP32Factory.Core.Services;

namespace ESP32Factory.App.Services;

public sealed record DetectedDevice(
    string Chip,
    string BoardId,
    int? FlashSizeMb,
    string RawChipInfo,
    string RawFlashInfo,
    string EfuseSummary)
{
    public string Summary => FlashSizeMb is int size
        ? $"{Chip}, Flash {size} MB"
        : $"{Chip}, объём Flash не определён";
}

public sealed class DeviceDetectionService(ExternalProcessRunner runner)
{
    public async Task<DetectedDevice> DetectAsync(
        string esptoolPath,
        string? espefusePath,
        string port,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(port))
            throw new ArgumentException("Сначала выберите COM-порт.", nameof(port));
        if (!File.Exists(esptoolPath))
            throw new FileNotFoundException("Не найден esptool.", esptoolPath);

        progress?.Report($"Определение микроконтроллера на {port}...");
        var chipCommand = CreateEsptoolCommand(esptoolPath, port, "chip_id");
        var chipResult = await runner.RunAsync(chipCommand, progress, cancellationToken);
        var chipText = chipResult.StandardOutput + Environment.NewLine + chipResult.StandardError;
        if (!chipResult.Succeeded)
            throw new InvalidOperationException(FormatConnectionError(port, chipResult, "определения микроконтроллера"));

        var chip = ParseChip(chipText);
        if (chip is null)
            throw new InvalidOperationException("esptool подключился, но не распознал семейство ESP32. Переведите плату в режим загрузчика кнопкой BOOT и повторите подключение.");

        progress?.Report("Микроконтроллер определён. Чтение идентификатора Flash...");
        var flashCommand = CreateEsptoolCommand(esptoolPath, port, "flash_id");
        var flashResult = await runner.RunAsync(flashCommand, progress, cancellationToken);
        var flashText = flashResult.StandardOutput + Environment.NewLine + flashResult.StandardError;
        if (!flashResult.Succeeded)
            throw new InvalidOperationException(FormatConnectionError(port, flashResult, "определения Flash"));

        var efuseSummary = "espefuse не найден в установленном toolchain; сведения eFuse не запрашивались.";
        if (!string.IsNullOrWhiteSpace(espefusePath) && File.Exists(espefusePath))
        {
            progress?.Report("Чтение eFuse (только безопасная команда summary)...");
            try
            {
                var efuseCommand = new ExternalCommand(
                    Path.GetFullPath(espefusePath),
                    ["--port", port, "summary", "--format", "json"],
                    Environment.CurrentDirectory);
                var efuseResult = await runner.RunAsync(efuseCommand, progress, cancellationToken);
                var efuseText = string.Join(Environment.NewLine,
                    new[] { efuseResult.StandardOutput, efuseResult.StandardError }
                        .Where(x => !string.IsNullOrWhiteSpace(x))).Trim();
                efuseSummary = efuseResult.Succeeded && !string.IsNullOrWhiteSpace(efuseText)
                    ? efuseText
                    : $"espefuse доступен, но чтение summary не удалось: {efuseText}";
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                efuseSummary = $"Чтение eFuse пропущено: {ex.Message}";
            }
        }

        return new DetectedDevice(
            chip, ToBoardId(chip), ParseFlashSize(flashText), chipText, flashText, efuseSummary);
    }

    public static string? ParseChip(string output) => DeviceOutputParser.ParseChip(output);

    public static int? ParseFlashSize(string output) => DeviceOutputParser.ParseFlashSize(output);

    private static string ToBoardId(string chip) => chip switch
    {
        "esp32s3" => "esp32s3",
        "esp32c3" => "esp32c3",
        _ => "esp32"
    };

    private static ExternalCommand CreateEsptoolCommand(string executable, string port, string operation) =>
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
