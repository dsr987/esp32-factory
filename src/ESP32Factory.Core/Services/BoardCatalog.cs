using ESP32Factory.Core.Models;

namespace ESP32Factory.Core.Services;

public static class BoardCatalog
{
    public static IReadOnlyList<BoardProfile> All { get; } =
    [
        new("esp32", "ESP32 DevKit", "esp32", "esp32:esp32:esp32",
            [4], true, "Классический ESP32: Flash 4 MB, Basic / Extended."),
        new("esp32c3", "ESP32-C3", "esp32c3", "esp32:esp32:esp32c3",
            [4], true, "ESP32-C3: Flash 4 MB, Basic / Extended."),
        new("esp32s3", "ESP32-S3", "esp32s3", "esp32:esp32:esp32s3",
            [4, 8, 16], true, "ESP32-S3: Flash 4 / 8 / 16 MB, Basic / Extended. Factory Reset пока доступен только для образа 16 MB.")
    ];

    public static BoardProfile GetRequired(string boardId) =>
        All.FirstOrDefault(x => x.Id.Equals(boardId, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"Неизвестный профиль платы: {boardId}.", nameof(boardId));

    public static long GetFlashSizeBytes(int flashSizeMb)
    {
        if (flashSizeMb is not (4 or 8 or 16))
            throw new ArgumentOutOfRangeException(nameof(flashSizeMb), "Поддерживаются Flash 4, 8 или 16 MB.");
        return checked((long)flashSizeMb * 1024 * 1024);
    }

    public static string GetPartitionCsvPath(
        string repositoryRoot,
        string boardId,
        int flashSizeMb,
        string layout)
    {
        var board = GetRequired(boardId);
        if (!board.FlashSizesMb.Contains(flashSizeMb))
            throw new ArgumentException($"Flash {flashSizeMb} MB не поддерживается профилем {board.Name}.");

        var normalizedLayout = NormalizeLayout(layout);
        var fileName = board.Id switch
        {
            "esp32" => $"{normalizedLayout}.csv",
            "esp32c3" when flashSizeMb == 4 => $"{normalizedLayout}-esp32c3-4mb.csv",
            "esp32s3" => $"{normalizedLayout}-esp32s3-{flashSizeMb}mb.csv",
            _ => throw new NotSupportedException($"Нет таблицы разделов для {board.Name}, Flash {flashSizeMb} MB.")
        };

        return Path.Combine(Path.GetFullPath(repositoryRoot), "partitions", fileName);
    }

    public static string? GetFactoryImageFileName(string boardId, int flashSizeMb, string layout)
    {
        var board = GetRequired(boardId);
        if (!board.FlashSizesMb.Contains(flashSizeMb))
            throw new ArgumentException($"Flash {flashSizeMb} MB не поддерживается профилем {board.Name}.");

        // Current CI produces S3 Factory images with a 16 MB flash header only.
        if (board.Id == "esp32s3" && flashSizeMb != 16)
            return null;

        var normalizedLayout = NormalizeLayout(layout);
        return board.Id == "esp32"
            ? $"factory-{normalizedLayout}.bin"
            : $"factory-{board.Id}-{normalizedLayout}.bin";
    }

    private static string NormalizeLayout(string layout) =>
        layout.Trim().ToLowerInvariant() switch
        {
            "basic" => "basic",
            "extended" => "extended",
            _ => throw new ArgumentException("Разметка должна быть Basic или Extended.", nameof(layout))
        };
}
