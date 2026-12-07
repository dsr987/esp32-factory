using ESP32Factory.Core.Models;

namespace ESP32Factory.Core.Services;

public static class EsptoolCommandBuilder
{
    public static ExternalCommand BuildFlashAppOnly(
        string esptoolPath,
        string chip,
        string serialPort,
        string bootApp0Path,
        string firmwarePath,
        string workingDirectory)
    {
        ValidateCommon(chip, serialPort);
        RequireFile(bootApp0Path, nameof(bootApp0Path));
        RequireFile(firmwarePath, nameof(firmwarePath));

        return Create(esptoolPath, workingDirectory,
        [
            "--chip", chip,
            "--port", serialPort,
            "--baud", "460800",
            "--after", "hard_reset",
            "write_flash",
            "--flash_mode", "dio",
            "--flash_freq", "40m",
            "--flash_size", "detect",
            "0xE000", Path.GetFullPath(bootApp0Path),
            "0x10000", Path.GetFullPath(firmwarePath)
        ]);
    }

    public static ExternalCommand BuildEraseFlash(
        string esptoolPath,
        string chip,
        string serialPort,
        string workingDirectory)
    {
        ValidateCommon(chip, serialPort);
        return Create(esptoolPath, workingDirectory,
        [
            "--chip", chip,
            "--port", serialPort,
            "--baud", "460800",
            "erase_flash"
        ]);
    }

    public static ExternalCommand BuildWriteFactoryImage(
        string esptoolPath,
        string chip,
        string serialPort,
        string factoryImagePath,
        string workingDirectory)
    {
        ValidateCommon(chip, serialPort);
        RequireFile(factoryImagePath, nameof(factoryImagePath));
        return Create(esptoolPath, workingDirectory,
        [
            "--chip", chip,
            "--port", serialPort,
            "--baud", "460800",
            "--after", "hard_reset",
            "write_flash",
            "--flash_mode", "dio",
            "--flash_freq", "40m",
            "--flash_size", "detect",
            "0x0", Path.GetFullPath(factoryImagePath)
        ]);
    }

    private static ExternalCommand Create(string executable, string workingDirectory, IReadOnlyList<string> args) =>
        new(Path.GetFullPath(executable), args, Path.GetFullPath(workingDirectory));

    private static void ValidateCommon(string chip, string serialPort)
    {
        if (string.IsNullOrWhiteSpace(chip))
            throw new ArgumentException("Не указан тип микроконтроллера.", nameof(chip));
        if (string.IsNullOrWhiteSpace(serialPort))
            throw new ArgumentException("Не выбран COM-порт.", nameof(serialPort));
    }

    private static void RequireFile(string path, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new FileNotFoundException("Необходимый файл не найден.", path);
    }
}
