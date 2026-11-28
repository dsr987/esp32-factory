using ESP32Factory.Core.Models;

namespace ESP32Factory.Core.Services;

public static class ArduinoCliCommandBuilder
{
    public static ExternalCommand BuildCompile(
        string cliPath,
        string fqbn,
        string sketchDirectory,
        string buildDirectory,
        string? configFile = null)
    {
        var sketch = Path.GetFullPath(sketchDirectory);
        var build = Path.GetFullPath(buildDirectory);
        var args = new List<string>();

        AddConfig(args, configFile);
        args.AddRange([
            "compile",
            "--fqbn", fqbn,
            "--build-path", build,
            "--build-property", "compiler.cpp.extra_flags=-DELEGANTOTA_USE_ASYNC_WEBSERVER=1",
            sketch
        ]);

        return new ExternalCommand(Path.GetFullPath(cliPath), args, sketch);
    }

    public static ExternalCommand BuildUpload(
        string cliPath,
        string fqbn,
        string sketchDirectory,
        string buildDirectory,
        string serialPort,
        string? configFile = null)
    {
        var sketch = Path.GetFullPath(sketchDirectory);
        var build = Path.GetFullPath(buildDirectory);
        var args = new List<string>();

        AddConfig(args, configFile);
        args.AddRange([
            "upload",
            "--input-dir", build,
            "--port", serialPort,
            "--fqbn", fqbn,
            sketch
        ]);

        return new ExternalCommand(Path.GetFullPath(cliPath), args, sketch);
    }

    private static void AddConfig(List<string> args, string? configFile)
    {
        if (string.IsNullOrWhiteSpace(configFile)) return;
        args.Add("--config-file");
        args.Add(Path.GetFullPath(configFile));
    }
}
