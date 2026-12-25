using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>A move to a newer .NET is easy to miss in docs, skills and agent rules, because nothing builds them.</summary>
[TestClass]
public partial class SdkVersionTests
{
    [TestMethod]
    public void Default_NamesOnlyTheDotNetVersionItUses()
    {
        var app = TemplateFixture.Generate("sdk-version", "App1");
        using var globalJson = JsonDocument.Parse(app.Read("global.json"));
        var major = globalJson.RootElement.GetProperty("sdk").GetProperty("version").GetString()!.Split('.')[0];

        var mentions = app.TextFiles()
            .SelectMany(f => DotNetVersion().Matches(app.Read(f)).Select(m => (File: f, m.Value, Major: m.Groups["major"].Value)))
            .ToList();

        mentions.Should().Contain(m => m.File.EndsWith(".md"));
        mentions.Where(m => m.Major != major).Select(m => $"{m.File}: {m.Value}").Should().BeEmpty();
    }

    [GeneratedRegex(@"\.NET (?<major>\d+)|\bnet(?<major>\d+)\.0", RegexOptions.IgnoreCase)]
    private static partial Regex DotNetVersion();
}
