using ESP32Factory.Core.Services;

namespace ESP32Factory.Core.Tests;

public class SketchStagingServiceTests
{
    [Fact]
    public void CopiesWholeSketchTreeAndSelectedPartitions()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source", "Demo");
        var staging = Path.Combine(root, "staging");
        var csv = Path.Combine(root, "basic.csv");
        try
        {
            Directory.CreateDirectory(Path.Combine(source, "assets"));
            File.WriteAllText(Path.Combine(source, "Demo.ino"), "void setup() {}");
            File.WriteAllText(Path.Combine(source, "web_page.h"), "const char page[] = \"ok\";");
            File.WriteAllText(Path.Combine(source, "assets", "page.html"), "<h1>hello</h1>");
            File.WriteAllText(Path.Combine(source, "partitions.csv"), "old layout");
            File.WriteAllText(csv, """
                nvs,data,nvs,0x9000,0x5000
                otadata,data,ota,0xE000,0x2000
                app0,app,ota_0,0x10000,0x140000
                app1,app,ota_1,0x150000,0x140000
                spiffs,data,spiffs,0x290000,0x160000
                coredump,data,coredump,0x3F0000,0x10000
                """);

            var result = SketchStagingService.Stage(source, staging, csv, 0x400000);

            Assert.True(result.IsValid);
            Assert.NotNull(result.StagedDirectory);
            Assert.True(File.Exists(Path.Combine(result.StagedDirectory!, "web_page.h")));
            Assert.True(File.Exists(Path.Combine(result.StagedDirectory!, "assets", "page.html")));
            Assert.Equal(File.ReadAllText(csv), File.ReadAllText(Path.Combine(result.StagedDirectory!, "partitions.csv")));
            Assert.Equal("old layout", File.ReadAllText(Path.Combine(source, "partitions.csv")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void RejectsSketchFolderWithoutMatchingInoFile()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "Demo");
        var csv = Path.Combine(root, "basic.csv");
        try
        {
            Directory.CreateDirectory(source);
            File.WriteAllText(Path.Combine(source, "OtherName.ino"), "void setup() {}");
            File.WriteAllText(csv, "nvs,data,nvs,0x9000,0x5000");
            var result = SketchStagingService.Stage(source, Path.Combine(root, "stage"), csv, 0x400000);
            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, x => x.Contains("Demo.ino"));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
