using ESP32Factory.Core.Services;

namespace ESP32Factory.Core.Tests;

public class EsptoolCommandBuilderTests
{
    [Fact]
    public void AppOnlyFlashWritesBootApp0AndApplicationAtExpectedOffsets()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var esptool = Path.Combine(root, "esptool.exe");
        var boot = Path.Combine(root, "boot_app0.bin");
        var app = Path.Combine(root, "firmware.bin");
        File.WriteAllBytes(boot, [1]);
        File.WriteAllBytes(app, [0xE9]);
        try
        {
            var command = EsptoolCommandBuilder.BuildFlashAppOnly(
                esptool, "esp32c3", "COM7", boot, app, root);

            Assert.Equal(Path.GetFullPath(esptool), command.Executable);
            Assert.Contains("esp32c3", command.Arguments);
            Assert.Contains("COM7", command.Arguments);
            Assert.Contains("0xE000", command.Arguments);
            Assert.Contains(Path.GetFullPath(boot), command.Arguments);
            Assert.Contains("0x10000", command.Arguments);
            Assert.Contains(Path.GetFullPath(app), command.Arguments);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FactoryResetUsesSeparateEraseAndWriteCommands()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var esptool = Path.Combine(root, "esptool.exe");
        var image = Path.Combine(root, "factory.bin");
        File.WriteAllBytes(image, [0xE9]);
        try
        {
            var erase = EsptoolCommandBuilder.BuildEraseFlash(esptool, "esp32s3", "COM4", root);
            var write = EsptoolCommandBuilder.BuildWriteFactoryImage(esptool, "esp32s3", "COM4", image, root);

            Assert.Equal("erase_flash", erase.Arguments[^1]);
            Assert.Contains("write_flash", write.Arguments);
            Assert.Contains("0x0", write.Arguments);
            Assert.Contains(Path.GetFullPath(image), write.Arguments);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AppOnlyFlashRejectsMissingBootApp0()
    {
        var root = Path.GetTempPath();
        var app = Path.Combine(root, Guid.NewGuid().ToString("N") + ".bin");
        File.WriteAllBytes(app, [0xE9]);
        try
        {
            Assert.Throws<FileNotFoundException>(() =>
                EsptoolCommandBuilder.BuildFlashAppOnly(
                    Path.Combine(root, "esptool.exe"), "esp32", "COM3",
                    Path.Combine(root, "missing.bin"), app, root));
        }
        finally
        {
            File.Delete(app);
        }
    }
}
