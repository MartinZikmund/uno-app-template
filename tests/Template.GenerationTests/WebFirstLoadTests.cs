using System.Text.Json;
using System.Xml.Linq;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>The web app's shorter list of fonts has to reach apps with the web platform, and no others.</summary>
[TestClass]
public class WebFirstLoadTests
{
    private const string List = "src/App1/Platforms/WebAssembly/Fonts/OpenSansWeb.ttf.manifest";
    private const string Docs = "docs/web-first-load.md";

    [TestMethod]
    public void WebPlatform_WaitsForTheListWithoutCondensedFaces()
    {
        var app = TemplateFixture.Generate("web-fonts", "App1", "--platforms", "wasm");

        using var list = JsonDocument.Parse(app.Read(List));
        var faces = list.RootElement.GetProperty("fonts").EnumerateArray().ToList();
        faces.Select(f => (f.GetProperty("font_weight").GetInt32(), f.GetProperty("font_style").GetString()))
            .Should().BeEquivalentTo(
                from weight in new[] { 300, 400, 500, 600, 700, 800 }
                from style in new[] { "Normal", "Italic" }
                select (weight, style),
                "a text gets the closest face when its own is missing");
        faces.Select(f => f.GetProperty("font_stretch").GetString()).Should().AllBe("Normal");

        // Program.cs asks for the place the project puts the list in.
        var link = Project(app).Descendants("Content").Single(c => c.Attribute("Include")?.Value.EndsWith("OpenSansWeb.ttf.manifest", StringComparison.Ordinal) == true);
        link.Parent!.Attribute("Condition")!.Value.Should().Be("'$(IsBrowserWasm)' == 'true'");
        var address = link.Attribute("Link")!.Value.Replace('\\', '/').Replace(".manifest", "");
        app.Read("src/App1/Platforms/WebAssembly/Program.cs").Should().Contain($"\"ms-appx:///{address}\"");
    }

    [TestMethod]
    public void NoWebPlatform_HasNoneOfIt()
    {
        var app = TemplateFixture.Generate("web-fonts-off", "App1", "--platforms", "desktop");

        app.Exists(List).Should().BeFalse();
        app.Exists(Docs).Should().BeFalse();
        app.Read("docs/README.md").Should().NotContain("web-first-load");
        app.Read("src/App1/App1.csproj").Should().NotContain("OpenSans").And.NotContain("IsBrowserWasm");
    }

    [TestMethod]
    public void WebPlatformWithoutPackaging_DoesNotMentionCloudflare()
    {
        var app = TemplateFixture.Generate("web-fonts-nopackaging", "App1", "--platforms", "wasm", "--packaging", "false");

        app.Read(Docs).Should().Contain("GitHub Pages").And.NotContain("Cloudflare");
    }

    private static XElement Project(GeneratedApp app) => XDocument.Parse(app.Read("src/App1/App1.csproj")).Root!;
}
