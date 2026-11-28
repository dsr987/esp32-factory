using ESP32Factory.Core.Services;

namespace ESP32Factory.Core.Tests;

public class ArduinoCliCommandBuilderTests
{
    [Fact]
    public void CompileCommandUsesSketchLocalPartitionWorkflowAndPinnedFqbn()
    {
        var command = ArduinoCliCommandBuilder.BuildCompile(
            @"C:\tools\arduino-cli.exe",
            "esp32:esp32:esp32",
            @"C:\work\Demo",
            @"C:\temp\build",
            @"C:\tools\arduino-cli.yaml");

        Assert.Equal(@"C:\tools\arduino-cli.exe", command.Executable);
        Assert.Equal(@"C:\work\Demo", command.WorkingDirectory);
        Assert.Equal(new[]
        {
            "--config-file", @"C:\tools\arduino-cli.yaml",
            "compile", "--fqbn", "esp32:esp32:esp32",
            "--build-path", @"C:\temp\build",
            "--build-property", "compiler.cpp.extra_flags=-DELEGANTOTA_USE_ASYNC_WEBSERVER=1",
            @"C:\work\Demo"
        }, command.Arguments);
    }

    [Fact]
    public void UploadCommandIncludesPortAndBuildDirectoryAsSeparateArguments()
    {
        var command = ArduinoCliCommandBuilder.BuildUpload(
            @"C:\tools\arduino-cli.exe",
            "esp32:esp32:esp32",
            @"C:\work\Demo",
            @"C:\temp\build",
            "COM7");

        Assert.Equal("upload", command.Arguments[0]);
        Assert.Contains("--input-dir", command.Arguments);
        Assert.Contains(@"C:\temp\build", command.Arguments);
        Assert.Contains("--port", command.Arguments);
        Assert.Contains("COM7", command.Arguments);
        Assert.Contains("esp32:esp32:esp32", command.Arguments);
    }
}
