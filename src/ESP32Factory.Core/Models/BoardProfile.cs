namespace ESP32Factory.Core.Models;

public sealed record BoardProfile(
    string Id,
    string Name,
    string Chip,
    string Fqbn,
    IReadOnlyList<int> FlashSizesMb,
    bool IsReady,
    string Status)
{
    public string DisplayName => Name;
}
