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

    [Fact]
    public void DoesNotOfferS3FactoryImageForNonSixteenMegabyteProfiles()
    {
        Assert.Null(BoardCatalog.GetFactoryImageFileName("esp32s3", 4, "Basic"));
        Assert.Null(BoardCatalog.GetFactoryImageFileName("esp32s3", 8, "Extended"));
        Assert.Equal("factory-esp32s3-basic.bin",
            BoardCatalog.GetFactoryImageFileName("esp32s3", 16, "Basic"));
    }

    [Fact]
    public void RejectsUnsupportedFlashCapacity()
    {
        Assert.Throws<ArgumentException>(() =>
            BoardCatalog.GetPartitionCsvPath(@"C:\repo", "esp32c3", 8, "Basic"));
    }
}
