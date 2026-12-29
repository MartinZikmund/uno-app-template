using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>The places outside the app that show the template's logo.</summary>
[TestClass]
public class LogoTests
{
    [TestMethod]
    public void Package_HasTheLogoAsItsIcon()
    {
        using var package = ZipFile.OpenRead(TemplateFixture.PackagePath);
        using var nuspec = package.Entries.Single(entry => entry.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open();

        var icon = XDocument.Load(nuspec).Descendants().Single(element => element.Name.LocalName == "icon").Value;

        PngSize(package.GetEntry(icon)!).Should().Be((128, 128), "nuget.org recommends that size");
    }

    [TestMethod]
    public void Package_HasTheLogoWhereVisualStudioLooksForIt()
    {
        using var package = ZipFile.OpenRead(TemplateFixture.PackagePath);

        package.GetEntry("content/UnoApp/.template.config/icon.png").Should().NotBeNull();
    }

    /// <summary>Uno.Sdk ignores artwork it can't find, and the loading screen then gets Uno's logo from Uno's server.</summary>
    [TestMethod]
    [DataRow("UnoIcon")]
    [DataRow("UnoSplashScreen")]
    public void Wizard_FindsTheAppsArtwork(string item)
    {
        var folder = Path.Combine(TemplateFixture.RepoRoot, "tools", "Wizard.Ui");

        var output = TemplateFixture.Run("dotnet", ["msbuild", "Wizard.Ui.csproj", $"-getItem:{item}", "-p:TargetFramework=net11.0-browserwasm"], folder);

        using var items = JsonDocument.Parse(output);
        items.RootElement.GetProperty("Items").GetProperty(item).EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("FullPath").GetString().Should().StartWith(Path.Combine(TemplateFixture.RepoRoot, "src", "AppTemplate", "Assets"));
    }

    /// <summary>A picture that doesn't exist leaves an empty space in the header, without an error.</summary>
    [TestMethod]
    public void Wizard_MakesThePictureInItsHeader()
    {
        var folder = Path.Combine(TemplateFixture.RepoRoot, "tools", "Wizard.Ui");
        var source = XDocument.Load(Path.Combine(folder, "MainPage.xaml")).Descendants()
            .Single(element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Name" && attribute.Value == "Logo"))
            .Attribute("Source")?.Value;

        var output = TemplateFixture.Run("dotnet", ["msbuild", "Wizard.Ui.csproj", "-getItem:UnoImage", "-p:TargetFramework=net11.0-browserwasm"], folder);

        using var items = JsonDocument.Parse(output);
        var image = items.RootElement.GetProperty("Items").GetProperty("UnoImage").EnumerateArray().Should().ContainSingle().Subject;
        source.Should().Be("ms-appx:///" + Path.ChangeExtension(image.GetProperty("Link").GetString(), ".png"));
        File.Exists(image.GetProperty("FullPath").GetString()).Should().BeTrue();
    }

    private static (int Width, int Height) PngSize(ZipArchiveEntry entry)
    {
        Span<byte> header = stackalloc byte[24];
        using var stream = entry.Open();
        stream.ReadExactly(header);
        return (BinaryPrimitives.ReadInt32BigEndian(header[16..]), BinaryPrimitives.ReadInt32BigEndian(header[20..]));
    }
}
