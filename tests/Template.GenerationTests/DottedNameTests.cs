using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// An app can be called Contoso.Photos. That works for namespaces, files and assemblies, but a class can't have a dot in
/// its name. <see cref="BuildTests"/> compiles such an app. This finds the cause without a build.
/// </summary>
[TestClass]
public class DottedNameTests
{
    [TestMethod]
    public void Code_HasNoDottedNameInsideAnIdentifier()
    {
        var app = TemplateFixture.Generate("dotted-name", "Contoso.Photos");
        Regex identifier = new(@"\w+Contoso\.Photos\w*|Contoso\.Photos\w+");

        var broken = app.AllFiles()
            .Where(file => Path.GetExtension(file) is ".cs" or ".xaml")
            .SelectMany(file => identifier.Matches(app.Read(file)).Select(match => $"{file}: {match.Value}"))
            .ToList();

        broken.Should().BeEmpty("a name in code can't have a dot. Leave AppTemplate out of it, or add a symbol like jsonContextName to template.json");
    }

    // Without a dot, both names have to stay what they always were, or 'mzuno-app upgrade --patch' would rename a class the
    // app has added to. 'dotnet new' takes more names than the wizards do. It cleans them up in code, but not in file names.
    [TestMethod]
    [DataRow("My_App", "My_AppJsonContext", "My_AppJsonContext")]
    [DataRow("Contoso-Photos", "Contoso-PhotosJsonContext", "Contoso_PhotosJsonContext")]
    [DataRow("2048Game", "2048GameJsonContext", "_2048GameJsonContext")]
    [DataRow("Contoso-Photos.Mobile", "Contoso-PhotosMobileJsonContext", "Contoso_PhotosMobileJsonContext")]
    public void JsonContext_LosesOnlyTheDots(string name, string file, string expected)
    {
        var app = TemplateFixture.Generate($"json-context-{name}", name);

        Directory.GetFiles(app.Path($"src/{name}.Core/Models"), "*JsonContext.cs").Select(Path.GetFileNameWithoutExtension)
            .Should().Equal(file);
        app.Read($"src/{name}.Core/Models/{file}.cs").Should().Contain($"public partial class {expected} : JsonSerializerContext");
        app.Read($"src/{name}/Services/Settings/Preferences.cs").Should().Contain($" {expected}.Default)");
    }
}
