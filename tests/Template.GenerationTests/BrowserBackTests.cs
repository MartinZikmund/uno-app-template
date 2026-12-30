using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>The browser's Back button is only for apps with the web platform, whatever else they leave out.</summary>
[TestClass]
public class BrowserBackTests
{
    private const string NavigationService = "src/App1/Services/Navigation/NavigationService.cs";

    private static readonly string[] _files =
    [
        "src/App1.Core/Navigation/BrowserBack.cs",
        "src/App1/Platforms/WebAssembly/BrowserHistory.cs",
        "tests/App1.Core.Tests/Navigation/BrowserBackTests.cs",
        "docs/browser-back.md",
    ];

    [TestMethod]
    public void WebPlatform_HasIt()
    {
        var app = TemplateFixture.Generate("browser-back", "App1", "--platforms", "wasm", "--file-picker", "false");

        _files.Should().OnlyContain(file => app.Exists(file));
        app.Read(NavigationService).Should().Contain("BrowserHistory.Connect()");
        app.Read("src/App1/App1.csproj").Should().Contain("<AllowUnsafeBlocks>true</AllowUnsafeBlocks>", "[JSImport] needs it, not only the file picker");
    }

    [TestMethod]
    public void NoWebPlatform_HasNoneOfIt()
    {
        var app = TemplateFixture.Generate("browser-back-off", "App1", "--platforms", "desktop", "--shell", "explorer");

        _files.Should().OnlyContain(file => !app.Exists(file));
        app.Read(NavigationService).Should().NotContain("Browser");
        app.Read("docs/README.md").Should().NotContain("browser-back");
        app.Read("docs/explorer.md").Should().NotContain("browser-back");
    }
}
