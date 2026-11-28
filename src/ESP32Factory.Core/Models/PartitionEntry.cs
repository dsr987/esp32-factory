namespace ESP32Factory.Core.Models;

public sealed record PartitionEntry(
    string Name,
    string Type,
    string SubType,
    long Offset,
    long Size)
{
    public long End => checked(Offset + Size);
}
