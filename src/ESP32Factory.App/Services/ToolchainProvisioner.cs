using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ESP32Factory.Core.Models;

namespace ESP32Factory.App.Services;

public sealed class ToolchainProvisioner(ExternalProcessRunner processRunner)
{
    private const string ArduinoCliVersion = "1.6.0";
    private const string ArduinoCliUrl =
        "https://github.com/arduino/arduino-cli/releases/download/v1.6.0/arduino-cli_1.6.0_Windows_64bit.zip";
    private const string ArduinoCliSha256 =
        "2769b9b282ce597db9679d8ec14d726d57004ca4205ef4d7a795bf36b6cdc9d8";
    private const string Esp32PackageIndex =
        "https://raw.githubusercontent.com/espressif/arduino-esp32/gh-pages/package_esp32_index.json";
    private const string Esp32CoreVersion = "2.0.9";

    private sealed record PinnedLibrary(
        string Name,
        string Version,
        string Repository,
        string Commit,
        string RequiredHeader);

    private static readonly PinnedLibrary[] RequiredLibraries =
    [
        new("AsyncTCP", "1.1.4", "dvarrel/AsyncTCP",
            "e049f0d8700947d93899b45fe142d01feb52fcab", "AsyncTCP.h"),
        new("ESPAsyncWebServer", "3.1.0", "lacamera/ESPAsyncWebServer",
            "3d5af8ff6b1057da0813941ebcfa1981c5434d40", "ESPAsyncWebServer.h"),
        new("ElegantOTA", "3.1.0", "ayushsharma82/ElegantOTA",
            "416b7f978d99e04bc7d12574341be71de818e836", "ElegantOTA.h")
    ];

    public async Task<ToolchainPaths> ProvisionAsync(IProgress<string>? progress = null)
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ESP32Factory", "toolchain");
        var binDirectory = Path.Combine(root, "bin");
        var dataDirectory = Path.Combine(root, "data");
        var downloadsDirectory = Path.Combine(root, "downloads");
        var userDirectory = Path.Combine(root, "user");
        var cliPath = Path.Combine(binDirectory, "arduino-cli.exe");
        var configPath = Path.Combine(root, "arduino-cli.yaml");

        Directory.CreateDirectory(binDirectory);
        Directory.CreateDirectory(dataDirectory);
        Directory.CreateDirectory(downloadsDirectory);
        Directory.CreateDirectory(userDirectory);

        await EnsureArduinoCliAsync(cliPath, downloadsDirectory, root, progress);

        await File.WriteAllTextAsync(configPath, CreateConfig(
            dataDirectory, downloadsDirectory, userDirectory), new UTF8Encoding(false));

        progress?.Report("Проверка установленного ESP32 Core...");
        await RunCliAsync(cliPath, configPath, ["core", "update-index"], root, progress);

        var installedCore = await RunCliAsync(
            cliPath, configPath, ["core", "list", "--json"], root, progress);
        if (IsCoreInstalled(installedCore.StandardOutput, Esp32CoreVersion))
        {
            progress?.Report($"ESP32 Core {Esp32CoreVersion} уже установлен; повторная загрузка не требуется.");
        }
        else
        {
            progress?.Report($"Установка Arduino ESP32 Core {Esp32CoreVersion}...");
            await RunCliAsync(cliPath, configPath,
                ["core", "install", $"esp32:esp32@{Esp32CoreVersion}"], root, progress);
        }

        await EnsureLibrariesAsync(userDirectory, downloadsDirectory, progress);

        var result = ToolchainLocator.Locate();
        if (!result.CanBuild)
            throw new InvalidOperationException("Arduino CLI завершил установку, но ESP32 Core 2.0.9 не найден.");
        if (!result.CanFlash)
            throw new InvalidOperationException("ESP32 Core установлен, но esptool.exe или boot_app0.bin не найден.");

        progress?.Report("Arduino CLI 1.6.0, ESP32 Core 2.0.9, esptool и boot_app0.bin готовы.");
        return result;
    }

    private static async Task EnsureLibrariesAsync(
        string userDirectory,
        string downloadsDirectory,
        IProgress<string>? progress)
    {
        var librariesDirectory = Path.Combine(userDirectory, "libraries");
        Directory.CreateDirectory(librariesDirectory);

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ESP32Factory/1.0");

        foreach (var library in RequiredLibraries)
        {
            var targetDirectory = Path.Combine(librariesDirectory, library.Name);
            var installedProperties = Path.Combine(targetDirectory, "library.properties");
            if (IsExpectedLibrary(installedProperties, library) &&
                File.Exists(Path.Combine(targetDirectory, "src", library.RequiredHeader)))
            {
                progress?.Report($"{library.Name} {library.Version} уже установлена.");
                continue;
            }

            progress?.Report($"Загрузка {library.Name} {library.Version} из GitHub ({library.Commit[..7]})...");
            var archivePath = Path.Combine(downloadsDirectory, $"{library.Name}-{library.Commit}.zip");
            var archiveUrl = $"https://codeload.github.com/{library.Repository}/zip/{library.Commit}";
            using (var response = await client.GetAsync(archiveUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var source = await response.Content.ReadAsStreamAsync();
                await using var destination = File.Create(archivePath);
                await source.CopyToAsync(destination);
            }

            await using (var archive = File.OpenRead(archivePath))
            {
                if (archive.Length == 0)
                    throw new InvalidDataException($"GitHub вернул пустой архив для {library.Name}.");
                var digest = Convert.ToHexString(await SHA256.HashDataAsync(archive)).ToLowerInvariant();
                progress?.Report($"{library.Name}: архив получен, SHA-256 {digest[..16]}…");
            }

            var extractDirectory = Path.Combine(downloadsDirectory, $"extract-{library.Name}");
            if (Directory.Exists(extractDirectory))
                Directory.Delete(extractDirectory, recursive: true);
            Directory.CreateDirectory(extractDirectory);
            ZipFile.ExtractToDirectory(archivePath, extractDirectory, overwriteFiles: true);

            var propertiesFile = Directory.EnumerateFiles(
                    extractDirectory, "library.properties", SearchOption.AllDirectories)
                .FirstOrDefault(path => IsExpectedLibrary(path, library));
            if (propertiesFile is null)
                throw new InvalidDataException(
                    $"Архив {library.Name} не содержит library.properties с ожидаемыми именем и версией {library.Version}.");

            var sourceDirectory = Path.GetDirectoryName(propertiesFile)!;
            if (!File.Exists(Path.Combine(sourceDirectory, "src", library.RequiredHeader)))
                throw new InvalidDataException(
                    $"В библиотеке {library.Name} отсутствует обязательный заголовок {library.RequiredHeader}.");

            if (Directory.Exists(targetDirectory))
                Directory.Delete(targetDirectory, recursive: true);
            Directory.Move(sourceDirectory, targetDirectory);
            Directory.Delete(extractDirectory, recursive: true);

            progress?.Report($"{library.Name} {library.Version} установлена из закреплённого GitHub commit.");
        }
    }

    private static bool IsExpectedLibrary(string propertiesPath, PinnedLibrary expected)
    {
        if (!File.Exists(propertiesPath))
            return false;

        var text = File.ReadAllText(propertiesPath);
        var name = Regex.Match(text, @"(?m)^name\\s*=\\s*(.+?)\\s*$");
        var version = Regex.Match(text, @"(?m)^version\\s*=\\s*(.+?)\\s*$");
        return name.Success &&
               version.Success &&
               name.Groups[1].Value.Trim().Equals(expected.Name, StringComparison.OrdinalIgnoreCase) &&
               version.Groups[1].Value.Trim().Equals(expected.Version, StringComparison.OrdinalIgnoreCase);
    }

    private async Task EnsureArduinoCliAsync(
        string cliPath,
        string downloadsDirectory,
        string workingDirectory,
        IProgress<string>? progress)
    {
        if (File.Exists(cliPath))
        {
            try
            {
                var existing = await processRunner.RunAsync(
                    new ExternalCommand(Path.GetFullPath(cliPath), ["version"], workingDirectory), progress);
                var versionText = existing.StandardOutput + Environment.NewLine + existing.StandardError;
                if (existing.Succeeded && HasExpectedCliVersion(versionText))
                {
                    progress?.Report($"Найден Arduino CLI {ArduinoCliVersion}.");
                    return;
                }

                progress?.Report("Найдена другая или неподходящая версия Arduino CLI; будет установлена закреплённая версия.");
            }
            catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
            {
                progress?.Report($"Существующий Arduino CLI не запускается ({ex.Message}); выполняется восстановление.");
            }
        }

        await DownloadArduinoCliAsync(cliPath, downloadsDirectory, progress);

        var verified = await processRunner.RunAsync(
            new ExternalCommand(Path.GetFullPath(cliPath), ["version"], workingDirectory), progress);
        var verifiedText = verified.StandardOutput + Environment.NewLine + verified.StandardError;
        if (!verified.Succeeded || !HasExpectedCliVersion(verifiedText))
            throw new InvalidOperationException(
                $"Не удалось подтвердить версию Arduino CLI {ArduinoCliVersion}. Вывод: {verifiedText.Trim()}");
    }

    private static bool HasExpectedCliVersion(string output) =>
        Regex.IsMatch(output, $@"\bVersion:\s*{Regex.Escape(ArduinoCliVersion)}(?:\s|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static bool IsCoreInstalled(string json, string expectedVersion)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var platforms = root.ValueKind switch
            {
                JsonValueKind.Array => root,
                JsonValueKind.Object when root.TryGetProperty("platforms", out var value) => value,
                _ => default
            };

            if (platforms.ValueKind != JsonValueKind.Array)
                return false;

            foreach (var platform in platforms.EnumerateArray())
            {
                if (!platform.TryGetProperty("id", out var id) ||
                    id.GetString()?.Equals("esp32:esp32", StringComparison.OrdinalIgnoreCase) != true)
                    continue;

                return platform.TryGetProperty("installed_version", out var installed) &&
                       installed.GetString()?.Equals(expectedVersion, StringComparison.OrdinalIgnoreCase) == true;
            }
        }
        catch (JsonException)
        {
            // An unrecognized CLI response is treated as "not installed"; the pinned install command is safe to retry.
        }

        return false;
    }

    private static async Task DownloadArduinoCliAsync(
        string destination,
        string downloadsDirectory,
        IProgress<string>? progress)
    {
        var archivePath = Path.Combine(downloadsDirectory, $"arduino-cli-{ArduinoCliVersion}.zip");
        var extractDirectory = Path.Combine(downloadsDirectory, $"arduino-cli-{ArduinoCliVersion}");
        progress?.Report($"Загрузка Arduino CLI {ArduinoCliVersion} с GitHub...");

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        using var response = await client.GetAsync(ArduinoCliUrl, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        await using (var source = await response.Content.ReadAsStreamAsync())
        await using (var target = File.Create(archivePath))
        {
            var buffer = new byte[128 * 1024];
            long received = 0;
            var total = response.Content.Headers.ContentLength ?? -1;
            int read;
            while ((read = await source.ReadAsync(buffer)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read));
                received += read;
                if (total > 0)
                    progress?.Report($"Загрузка Arduino CLI: {received * 100 / total}%");
            }
        }

        await using (var archive = File.OpenRead(archivePath))
        {
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(archive)).ToLowerInvariant();
            if (!hash.Equals(ArduinoCliSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SHA-256 архива Arduino CLI не совпадает. Установка остановлена.");
        }

        if (Directory.Exists(extractDirectory))
            Directory.Delete(extractDirectory, recursive: true);
        Directory.CreateDirectory(extractDirectory);
        ZipFile.ExtractToDirectory(archivePath, extractDirectory, overwriteFiles: true);

        var extractedCli = Path.Combine(extractDirectory, "arduino-cli.exe");
        if (!File.Exists(extractedCli))
            throw new FileNotFoundException("В архиве Arduino CLI не найден arduino-cli.exe.");

        File.Copy(extractedCli, destination, overwrite: true);
        progress?.Report("Arduino CLI загружен, SHA-256 проверен.");
    }

    private async Task<ProcessRunResult> RunCliAsync(
        string cliPath,
        string configPath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IProgress<string>? progress)
    {
        var args = new List<string> { "--config-file", configPath };
        args.AddRange(arguments);
        var command = new ExternalCommand(Path.GetFullPath(cliPath), args, workingDirectory);
        var result = await processRunner.RunAsync(command, progress);
        if (!result.Succeeded)
        {
            var details = string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardOutput
                : result.StandardError;
            throw new InvalidOperationException(
                $"Команда Arduino CLI завершилась с кодом {result.ExitCode}: {details}");
        }

        return result;
    }

    private static string CreateConfig(string data, string downloads, string user)
    {
        static string YamlPath(string value) =>
            Path.GetFullPath(value).Replace('\\', '/');

        return $"""
            board_manager:
              additional_urls:
                - "{Esp32PackageIndex}"
            directories:
              data: "{YamlPath(data)}"
              downloads: "{YamlPath(downloads)}"
              user: "{YamlPath(user)}"
            """;
    }
}
