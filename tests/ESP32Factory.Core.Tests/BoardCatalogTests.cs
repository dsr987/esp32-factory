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
    [InlineData("Basic", "factory-basic.bin")]
    [InlineData("Extended", "factory-extended.bin")]
    public void OffersFactoryImagesOnlyForClassicEsp32(string layout, string expectedFile)
    {
        Assert.Equal(expectedFile, BoardCatalog.GetFactoryImageFileName("esp32", 4, layout));
        Assert.Null(BoardCatalog.GetFactoryImageFileName("esp32c3", 4, layout));
        Assert.Null(BoardCatalog.GetFactoryImageFileName("esp32s3", 16, layout));
    }

    [Fact]
    public void RejectsUnsupportedFlashCapacity()
    {
        Assert.Throws<ArgumentException>(() =>
            BoardCatalog.GetPartitionCsvPath(@"C:\repo", "esp32c3", 8, "Basic"));
    }
}
