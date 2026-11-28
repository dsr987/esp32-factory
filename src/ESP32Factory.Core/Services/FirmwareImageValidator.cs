namespace ESP32Factory.Core.Services;

public sealed record FirmwareImageValidationResult(bool IsValid, long Size, string Message);

public static class FirmwareImageValidator
{
    private const byte EspImageMagic = 0xE9;

    public static FirmwareImageValidationResult Validate(string path, long otaSlotSize)
    {
        if (!File.Exists(path))
            return new(false, 0, "Файл не найден.");

        var info = new FileInfo(path);
        if (info.Length == 0)
            return new(false, 0, "Файл пуст.");

        using var stream = File.OpenRead(path);
        var magic = stream.ReadByte();
        if (magic != EspImageMagic)
            return new(false, info.Length, "Не найден ESP image magic 0xE9. Возможно, выбран не app-only BIN.");

        if (info.Length > otaSlotSize)
            return new(false, info.Length,
                $"Размер BIN ({info.Length:N0} байт) превышает OTA-слот ({otaSlotSize:N0} байт).");

        return new(true, info.Length, "Формат и размер BIN прошли базовую проверку.");
    }
}
