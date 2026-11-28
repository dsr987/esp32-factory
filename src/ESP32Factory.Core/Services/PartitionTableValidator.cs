using System.Globalization;
using ESP32Factory.Core.Models;

namespace ESP32Factory.Core.Services;

public sealed record PartitionValidationResult(
    bool IsValid,
    IReadOnlyList<PartitionEntry> Entries,
    IReadOnlyList<string> Errors)
{
    public long? OtaSlotSize => Entries
        .Where(x => x.Type.Equals("app", StringComparison.OrdinalIgnoreCase)
                    && x.SubType.StartsWith("ota_", StringComparison.OrdinalIgnoreCase))
        .Select(x => x.Size)
        .DefaultIfEmpty()
        .Min() is var size && size > 0 ? size : null;
}

public static class PartitionTableValidator
{
    private const long AppAlignment = 0x10000;
    private const long DataAlignment = 0x1000;

    public static PartitionValidationResult Validate(string csv, long flashSizeBytes)
    {
        var entries = new List<PartitionEntry>();
        var errors = new List<string>();
        long nextOffset = 0;
        var lineNumber = 0;

        foreach (var rawLine in csv.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            lineNumber++;
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            var cells = line.Split(',').Select(x => x.Trim()).ToArray();
            if (cells.Length < 5)
            {
                errors.Add($"Строка {lineNumber}: ожидается минимум 5 CSV-колонок.");
                continue;
            }

            try
            {
                var name = cells[0];
                var type = cells[1];
                var subtype = cells[2];
                var alignment = type.Equals("app", StringComparison.OrdinalIgnoreCase)
                    ? AppAlignment : DataAlignment;
                var offset = cells[3].Length == 0
                    ? AlignUp(nextOffset, alignment)
                    : ParseNumber(cells[3]);
                var size = ParseNumber(cells[4]);

                if (string.IsNullOrWhiteSpace(name))
                    throw new FormatException("пустое имя раздела");
                if (size <= 0)
                    throw new FormatException("размер должен быть больше нуля");
                if (offset < 0 || offset % alignment != 0)
                    throw new FormatException($"смещение должно быть выровнено по 0x{alignment:X}");

                var entry = new PartitionEntry(name, type, subtype, offset, size);
                entries.Add(entry);
                nextOffset = entry.End;
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                errors.Add($"Строка {lineNumber}: {ex.Message}.");
            }
        }

        foreach (var duplicate in entries.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                     .Where(x => x.Count() > 1))
            errors.Add($"Повторяется имя раздела: {duplicate.Key}.");

        var ordered = entries.OrderBy(x => x.Offset).ToArray();
        for (var i = 0; i < ordered.Length; i++)
        {
            var entry = ordered[i];
            if (entry.End > flashSizeBytes)
                errors.Add($"{entry.Name}: конец 0x{entry.End:X} выходит за границу Flash 0x{flashSizeBytes:X}.");
            if (i > 0 && entry.Offset < ordered[i - 1].End)
                errors.Add($"Пересечение разделов {ordered[i - 1].Name} и {entry.Name}.");
        }

        return new PartitionValidationResult(errors.Count == 0, ordered, errors);
    }

    private static long ParseNumber(string value)
    {
        value = value.Trim();
        if (value.EndsWith('K') || value.EndsWith('k'))
            return checked(long.Parse(value[..^1], CultureInfo.InvariantCulture) * 1024);
        if (value.EndsWith('M') || value.EndsWith('m'))
            return checked(long.Parse(value[..^1], CultureInfo.InvariantCulture) * 1024 * 1024);
        return value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? long.Parse(value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : long.Parse(value, CultureInfo.InvariantCulture);
    }

    private static long AlignUp(long value, long alignment) =>
        checked((value + alignment - 1) / alignment * alignment);
}
