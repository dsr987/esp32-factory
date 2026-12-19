using System.IO;

namespace ESP32Factory.App.Services;

public sealed record ToolchainPaths(
    string? ArduinoCli,
    string? Esptool,
    string? Espefuse,
    string? BootApp0,
    string? ArduinoConfigFile,
    string? Esp32CoreDirectory,
    string PartitionDirectory)
{
    public bool CanBuild => ArduinoCli is not null &&
                            Esp32CoreDirectory is not null &&
                            File.Exists(Path.Combine(Esp32CoreDirectory, "platform.txt"));
    public bool CanFlash => Esptool is not null && BootApp0 is not null;
}

public static class ToolchainLocator
{
    public static ToolchainPaths Locate()
    {
        var appRoot = AppContext.BaseDirectory;
        var localRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ESP32Factory", "toolchain");
        var managedData = Path.Combine(localRoot, "data");
        var systemData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Arduino15");

        var cli = FirstExisting(
            Path.Combine(appRoot, "tools", "arduino-cli.exe"),
            Path.Combine(localRoot, "bin", "arduino-cli.exe"),
            Path.Combine(localRoot, "arduino-cli.exe"));

        var configFile = FirstExisting(Path.Combine(localRoot, "arduino-cli.yaml"));
        var usesManagedConfig = configFile is not null;
        var managedCore = Path.Combine(managedData, "packages", "esp32", "hardware", "esp32", "2.0.9");
        var systemCore = Path.Combine(systemData, "packages", "esp32", "hardware", "esp32", "2.0.9");

        // A managed CLI config points to the managed data directory. Do not report
        // a system-wide Arduino IDE core as usable by that isolated CLI instance.
        var core = usesManagedConfig
            ? FirstExistingDirectory(managedCore)
            : FirstExistingDirectory(systemCore, managedCore);

        var esptool = FirstExisting(
            Path.Combine(appRoot, "tools", "esptool.exe"),
            Path.Combine(localRoot, "esptool.exe"),
            Path.Combine(appRoot, "esptool-windows-amd64", "esptool.exe"));

        esptool ??= usesManagedConfig
            ? FindLatest(Path.Combine(managedData, "packages", "esp32", "tools", "esptool_py"), "esptool.exe")
            : FindLatest(Path.Combine(systemData, "packages", "esp32", "tools", "esptool_py"), "esptool.exe")
              ?? FindLatest(Path.Combine(managedData, "packages", "esp32", "tools", "esptool_py"), "esptool.exe");

        var espefuse = FirstExisting(
            Path.Combine(appRoot, "tools", "espefuse.exe"),
            Path.Combine(localRoot, "espefuse.exe"),
            esptool is null ? string.Empty : Path.Combine(Path.GetDirectoryName(esptool)!, "espefuse.exe"));

        if (espefuse is null)
        {
            espefuse = usesManagedConfig
                ? FindLatest(Path.Combine(managedData, "packages", "esp32", "tools", "esptool_py"), "espefuse.exe")
                : FindLatest(Path.Combine(systemData, "packages", "esp32", "tools", "esptool_py"), "espefuse.exe")
                  ?? FindLatest(Path.Combine(managedData, "packages", "esp32", "tools", "esptool_py"), "espefuse.exe");
        }

        var bootApp0 = FirstExisting(
            Path.Combine(appRoot, "tools", "boot_app0.bin"),
            Path.Combine(localRoot, "boot_app0.bin"));

        bootApp0 ??= core is null
            ? null
            : FirstExisting(Path.Combine(core, "tools", "partitions", "boot_app0.bin"));

        return new ToolchainPaths(
            cli,
            esptool,
            espefuse,
            bootApp0,
            configFile,
            core,
            Path.Combine(appRoot, "partitions"));
    }

    private static string? FirstExisting(params string[] paths) =>
        paths.FirstOrDefault(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path));

    private static string? FirstExistingDirectory(params string[] paths) =>
        paths.FirstOrDefault(Directory.Exists);

    private static string? FindLatest(string root, string fileName)
    {
        if (!Directory.Exists(root)) return null;
        return Directory.EnumerateDirectories(root)
            .OrderByDescending(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(x => Path.Combine(x, fileName))
            .FirstOrDefault(File.Exists);
    }
}
