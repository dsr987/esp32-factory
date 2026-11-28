using ESP32Factory.Core.Services;

namespace ESP32Factory.Core.Tests;

public class FirmwareImageValidatorTests
{
    [Fact]
    public void AcceptsAppImageWithinSlot()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, [0xE9, 0x01, 0x02, 0x03]);
            var result = FirmwareImageValidator.Validate(path, 1024);
            Assert.True(result.IsValid);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RejectsMergedOrUnknownImageMagic()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, [0x00, 0x01, 0x02]);
            var result = FirmwareImageValidator.Validate(path, 1024);
            Assert.False(result.IsValid);
            Assert.Contains("0xE9", result.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RejectsImageLargerThanOtaSlot()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, [0xE9, 0x01, 0x02, 0x03, 0x04]);
            var result = FirmwareImageValidator.Validate(path, 4);
            Assert.False(result.IsValid);
            Assert.Contains("превышает", result.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
