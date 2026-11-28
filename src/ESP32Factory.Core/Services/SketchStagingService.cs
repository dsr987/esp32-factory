using ESP32Factory.Core.Services;

namespace ESP32Factory.Core.Services;

public sealed record SketchStagingResult(
    bool IsValid,
    string? StagedDirectory,
    IReadOnlyList<string> Errors);

public static class SketchStagingService
{
    public static SketchStagingResult Stage(
        string sourceDirectory,
        string stagingRoot,
        string partitionCsvPath,
        long flashSizeBytes)
    {
        var errors = new List<string>();
        if (!Directory.Exists(sourceDirectory))
            return new(false, null, ["Каталог скетча не найден."]);
        if (!File.Exists(partitionCsvPath))
            return new(false, null, ["Файл таблицы разделов не найден."]);

        var source = Path.GetFullPath(sourceDirectory);
        var folderName = new DirectoryInfo(source).Name;
        var primarySketch = Path.Combine(source, folderName + ".ino");
        if (!File.Exists(primarySketch))
        {
            var available = Directory.EnumerateFiles(source, "*.ino", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .ToArray();
            var hint = available.Length == 0
                ? "В корне каталога нет .ino-файла."
                : $"Имя основного файла должно совпадать с именем каталога ({folderName}.ino). Найдено: {string.Join(", ", available)}.";
            return new(false, null, [hint]);
        }

        var csv = File.ReadAllText(partitionCsvPath);
        var validation = PartitionTableValidator.Validate(csv, flashSizeBytes);
        if (!validation.IsValid)
            return new(false, null, validation.Errors);

        var destination = Path.Combine(Path.GetFullPath(stagingRoot), folderName);
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
            return new(false, null, ["Временный каталог не должен совпадать с исходным каталогом скетча."]);

        try
        {
            if (Directory.Exists(destination))
                Directory.Delete(destination, recursive: true);
            Directory.CreateDirectory(destination);

            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(source, file);
                if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(part => part.Equals(".git", StringComparison.OrdinalIgnoreCase)))
                    continue;

                var target = Path.Combine(destination, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, overwrite: true);
            }

            // ESP32 Arduino Core 2.0.9 detects this sketch-local file before using a core default.
            File.Copy(partitionCsvPath, Path.Combine(destination, "partitions.csv"), overwrite: true);
            return new(true, destination, []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Не удалось подготовить копию скетча: {ex.Message}");
            return new(false, null, errors);
        }
    }
}
