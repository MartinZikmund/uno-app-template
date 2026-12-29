using System.Xml.Linq;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// 'dotnet new' also takes names that can't be a namespace, such as Contoso-Photos, and writes Contoso_Photos in the files.
/// The files and folders need that name too, or the solution and the project references lead nowhere.
/// </summary>
[TestClass]
public class CleanedNameTests
{
    [TestMethod]
    [DataRow("Contoso-Photos", "Contoso_Photos")]
    [DataRow("Contoso Photos", "Contoso_Photos")]
    [DataRow("2048Game", "_2048Game")]
    [DataRow("Contoso.2048", "Contoso._2048")]
    public void SolutionAndProjectReferences_PointToFilesThatExist(string name, string cleanName)
    {
        var app = TemplateFixture.Generate($"cleaned-{name}", name);

        var references = app.AllFiles()
            .Where(file => Path.GetExtension(file) is ".csproj" or ".slnx")
            .SelectMany(file => XDocument.Parse(app.Read(file)).Descendants()
                .Where(element => element.Name.LocalName is "ProjectReference" or "Project")
                .Select(element => (string?)element.Attribute("Include") ?? (string?)element.Attribute("Path"))
                .OfType<string>()
                .Select(path => Path.GetFullPath(app.Path(Path.Combine(Path.GetDirectoryName(file)!, path.Replace('\\', '/'))))))
            .ToList();

        references.Should().NotBeEmpty();
        references.Should().OnlyContain(path => File.Exists(path));
        app.Exists($"src/{cleanName}.slnx").Should().BeTrue();
    }

    // Android would put the x there itself, and then its id differs from the other platforms.
    [TestMethod]
    [DataRow("2048Game", "_2048Game", "com.example.x2048game")]
    [DataRow("Contoso.2048", "Contoso._2048", "com.example.contoso2048")]
    [DataRow("Contoso-Photos", "Contoso_Photos", "com.example.contosophotos")]
    public void DefaultAppId_HasALetterFirstInEachPart(string name, string cleanName, string expected)
    {
        var app = TemplateFixture.Generate($"cleaned-id-{name}", name);

        app.Read($"src/{cleanName}/{cleanName}.csproj").Should().Contain($"<ApplicationId>{expected}</ApplicationId>");
    }
}
