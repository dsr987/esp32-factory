using System.IO.Ports;

namespace ESP32Factory.App.Services;

public static class SerialPortService
{
    public static IReadOnlyList<string> GetPortNames() =>
        SerialPort.GetPortNames()
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();
}
