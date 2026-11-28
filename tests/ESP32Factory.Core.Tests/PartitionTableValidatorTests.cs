using ESP32Factory.Core.Services;

namespace ESP32Factory.Core.Tests;

public class PartitionTableValidatorTests
{
    private const string ValidBasic = """
        nvs,data,nvs,0x9000,0x5000
        otadata,data,ota,0xE000,0x2000
        app0,app,ota_0,0x10000,0x140000
        app1,app,ota_1,0x150000,0x140000
        spiffs,data,spiffs,0x290000,0x160000
        coredump,data,coredump,0x3F0000,0x10000
        """;

    [Fact]
    public void AcceptsExistingBasicLayout()
    {
        var result = PartitionTableValidator.Validate(ValidBasic, 0x400000);
        Assert.True(result.IsValid);
        Assert.Equal(0x140000L, result.OtaSlotSize);
    }

    [Fact]
    public void RejectsOverlappingPartitions()
    {
        var csv = ValidBasic.Replace("0x150000", "0x140000");
        var result = PartitionTableValidator.Validate(csv, 0x400000);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, x => x.Contains("Пересечение"));
    }

    [Fact]
    public void RejectsPartitionOutsideFlash()
    {
        var result = PartitionTableValidator.Validate(ValidBasic, 0x300000);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, x => x.Contains("границу Flash"));
    }

    [Fact]
    public void SupportsImplicitAlignedOffsets()
    {
        const string csv = """
            nvs,data,nvs,0x9000,0x5000
            app0,app,ota_0,,0x100000
            """;
        var result = PartitionTableValidator.Validate(csv, 0x400000);
        Assert.True(result.IsValid);
        Assert.Equal(0x10000, result.Entries.Single(x => x.Name == "app0").Offset);
    }
}
