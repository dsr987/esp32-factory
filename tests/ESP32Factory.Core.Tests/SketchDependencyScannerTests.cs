using ESP32Factory.Core.Services;

namespace ESP32Factory.Core.Tests;

public class SketchDependencyScannerTests
{
    [Fact]
    public void ReportsOnlyHeadersThatCannotBeResolved()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var sketch = Path.Combine(root, "Demo");
        var libraries = Path.Combine(root, "libraries", "MyLibrary", "src");
        try
        {
            Directory.CreateDirectory(sketch);
            Directory.CreateDirectory(libraries);
            File.WriteAllText(Path.Combine(sketch, "Demo.ino"), """
                #include <Arduino.h>
                #include "local_config.h"
                #include <MyLibrary.h>
                #include <MissingLibrary.h>
                """);
            File.WriteAllText(Path.Combine(sketch, "local_config.h"), "#pragma once");
            File.WriteAllText(Path.Combine(libraries, "MyLibrary.h"), "#pragma once");

            var missing = SketchDependencyScanner.FindMissingHeaders(sketch, [Path.Combine(root, "libraries")]);

            var dependency = Assert.Single(missing);
            Assert.Equal("MissingLibrary.h", dependency.Header);
            Assert.Equal("Demo.ino", dependency.ReferencedBy);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ReturnsEmptyWhenAllHeadersAreAvailable()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var sketch = Path.Combine(root, "Demo");
        try
        {
            Directory.CreateDirectory(sketch);
            File.WriteAllText(Path.Combine(sketch, "Demo.ino"), """
                #include <Arduino.h>
                #include "config.h"
                """);
            File.WriteAllText(Path.Combine(sketch, "config.h"), "#pragma once");

            var missing = SketchDependencyScanner.FindMissingHeaders(sketch, []);

            Assert.Empty(missing);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
