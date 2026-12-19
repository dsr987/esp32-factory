using ESP32Factory.App.Services;

namespace ESP32Factory.Core.Tests;

public class DeviceDetectionServiceTests
{
    [Theory]
    [InlineData("Chip is ESP32-S3 (revision v0.2)", "esp32s3")]
    [InlineData("Chip is ESP32-C3 (revision v0.4)", "esp32c3")]
    [InlineData("Chip is ESP32-D0WD-V3", "esp32")]
    public void ParseChipRecognizesSupportedFamilies(string output, string expected) =>
        Assert.Equal(expected, DeviceDetectionService.ParseChip(output));

    [Theory]
    [InlineData("Detected flash size: 4MB", 4)]
    [InlineData("Detected flash size: 8 MB", 8)]
    [InlineData("Detected flash size: 16MB", 16)]
    [InlineData("Detected flash size: 2MB", null)]
    [InlineData("Flash ID read successfully", null)]
    public void ParseFlashSizeOnlyReturnsSupportedCapacities(string output, int? expected) =>
        Assert.Equal(expected, DeviceDetectionService.ParseFlashSize(output));
}
