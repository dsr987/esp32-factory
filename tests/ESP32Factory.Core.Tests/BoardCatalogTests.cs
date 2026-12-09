using ESP32Factory.Core.Services;

namespace ESP32Factory.Core.Tests;

public class BoardCatalogTests
{
    [Theory]
    [InlineData("esp32", 4, "Basic", "basic.csv")]
    [InlineData("esp32c3", 4, "Extended", "extended-esp32c3-4mb.csv")]
    [InlineData("esp32s3", 8, "Basic", "basic-esp32s3-8mb.csv")]
    [InlineData("esp32s3", 16, "Extended", "extended-esp32s3-16mb.csv")]
    public void ResolvesBoardSpecificPartitionCsv(
        string board, int flash, string layout, string expectedFile)
    {
        var path = BoardCatalog.GetPartitionCsvPath(@"C:\repo", board, flash, layout);
        Assert.EndsWith(Path.Combine("partitions", expectedFile), path, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("esp32", 4, "Basic", "factory-basic.bin")]
    [InlineData("esp32", 4, "Extended", "factory-extended.bin")]
    [InlineData("esp32c3", 4, "Basic", "factory-esp32c3-4mb-basic.bin")]
    [InlineData("esp32c3", 4, "Extended", "factory-esp32c3-4mb-extended.bin")]
    [InlineData("esp32s3", 4, "Basic", "factory-esp32s3-4mb-basic.bin")]
    [InlineData("esp32s3", 8, "Extended", "factory-esp32s3-8mb-extended.bin")]
    [InlineData("esp32s3", 16, "Basic", "factory-esp32s3-16mb-basic.bin")]
    public void ResolvesMatchingFactoryImageForEverySupportedProfile(
        string board, int flash, string layout, string expectedFile)
    {
        Assert.Equal(expectedFile, BoardCatalog.GetFactoryImageFileName(board, flash, layout));
    }

    [Fact]
    public void RejectsUnsupportedFlashCapacity()
    {
        Assert.Throws<ArgumentException>(() =>
            BoardCatalog.GetPartitionCsvPath(@"C:\repo", "esp32c3", 8, "Basic"));
    }
}
