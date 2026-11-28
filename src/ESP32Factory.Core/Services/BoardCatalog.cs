using ESP32Factory.Core.Models;

namespace ESP32Factory.Core.Services;

public static class BoardCatalog
{
    public static IReadOnlyList<BoardProfile> All { get; } =
    [
        new("esp32", "ESP32 DevKit", "esp32", "esp32:esp32:esp32",
            [4], true, "Профиль ESP32 готов: Basic / Extended, Flash 4 MB. Движок прошивки в разработке."),
        new("esp32c3", "ESP32-C3", "esp32c3", "esp32:esp32:esp32c3",
            [4], false, "Профиль платы подготовлен; таблицы и Factory-образы ещё не добавлены."),
        new("esp32s3", "ESP32-S3", "esp32s3", "esp32:esp32:esp32s3",
            [4, 8, 16], false, "Профиль платы подготовлен; таблицы и Factory-образы ещё не добавлены.")
    ];
}
