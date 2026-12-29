using System.Xml.Linq;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>An app can't check this itself, because it may put keys together at runtime.</summary>
[TestClass]
public class UnusedTextTests
{
    [TestMethod]
    public void FeaturesOff_TakeTheirTextsWithThem()
    {
        var app = TemplateFixture.Generate(
            "unused-texts", "App1",
            "--http", "false", "--sqlite", "false", "--secret-store", "false", "--dialogs", "false", "--launcher", "false", "--rating", "false",
            "--share", "false", "--file-picker", "false", "--display-request", "false", "--file-logging", "false", "--language-picker", "false", "--worktree-identity", "false");
        var source = string.Concat(app.AllFiles().Where(f => f.StartsWith("src/") && Path.GetExtension(f) is ".cs" or ".xaml").Select(app.Read));

        // EnumLocalizationConverter puts the ElementTheme keys together.
        var unused = XDocument.Parse(app.Read("src/App1/Strings/en/Resources.resw")).Root!.Elements("data")
            .Select(text => text.Attribute("name")!.Value)
            .Where(key => !key.StartsWith("ElementTheme_") && !source.Contains($"\"{key}\"") && !source.Contains($"Key={key}}}"));

        unused.Should().Equal([], "these texts need the markers of the feature that shows them");
    }
}
