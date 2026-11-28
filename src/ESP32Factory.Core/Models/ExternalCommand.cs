namespace ESP32Factory.Core.Models;

public sealed record ExternalCommand(
    string Executable,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory);
