using System.Text.RegularExpressions;

namespace ESP32Factory.Core.Services;

public sealed record MissingSketchDependency(string Header, string ReferencedBy);

public static class SketchDependencyScanner
{
    private static readonly Regex IncludePattern = new(
        @"^\\s*#\\s*include\\s*[<""]([^>""]+)[>""]",
        RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly HashSet<string> CompilerHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "algorithm", "array", "atomic", "bitset", "cassert", "cctype", "cerrno",
        "cfloat", "chrono", "cmath", "complex", "cstddef", "cstdint", "cstdio",
        "cstdlib", "cstring", "ctime", "deque", "exception", "filesystem", "fstream",
        "functional", "initializer_list", "iomanip", "ios", "iostream", "iterator",
        "limits", "list", "map", "memory", "mutex", "numeric", "optional", "queue",
        "set", "sstream", "stack", "stdexcept", "string", "string_view", "thread",
        "tuple", "type_traits", "unordered_map", "unordered_set", "utility", "variant",
        "vector", "cassert", "cinttypes", "climits", "cstdarg", "cwchar", "cwctype"
    };

    public static IReadOnlyList<MissingSketchDependency> FindMissingHeaders(
        string sketchDirectory,
        IEnumerable<string> searchRoots)
    {
        if (!Directory.Exists(sketchDirectory))
            throw new DirectoryNotFoundException($"Каталог скетча не найден: {sketchDirectory}");

        var availableHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddHeaders(sketchDirectory, availableHeaders);

        foreach (var root in searchRoots.Where(Directory.Exists))
            AddHeaders(root, availableHeaders);

        var missing = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sourceExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".ino", ".h", ".hpp", ".hh", ".cpp", ".c", ".cc" };

        foreach (var file in Directory.EnumerateFiles(sketchDirectory, "*", SearchOption.AllDirectories))
        {
            if (!sourceExtensions.Contains(Path.GetExtension(file)))
                continue;

            var content = File.ReadAllText(file);
            foreach (Match match in IncludePattern.Matches(content))
            {
                var header = match.Groups[1].Value.Replace('\\\\', '/');
                var name = Path.GetFileName(header);
                if (string.IsNullOrWhiteSpace(name) ||
                    CompilerHeaders.Contains(name) ||
                    availableHeaders.Contains(name))
                    continue;

                missing.TryAdd(header, Path.GetRelativePath(sketchDirectory, file));
            }
        }

        return missing
            .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x => new MissingSketchDependency(x.Key, x.Value))
            .ToArray();
    }

    private static void AddHeaders(string root, ISet<string> headers)
    {
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var extension = Path.GetExtension(file);
            if (extension.Equals(".h", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".hpp", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".hh", StringComparison.OrdinalIgnoreCase))
                headers.Add(Path.GetFileName(file));
        }
    }
}
