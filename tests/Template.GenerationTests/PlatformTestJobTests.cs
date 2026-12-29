using AwesomeAssertions;
using YamlDotNet.RepresentationModel;

namespace Template.GenerationTests;

/// <summary>The job that tests the token storage on its own system. Windows and macOS runners cost extra in private repositories.</summary>
[TestClass]
public class PlatformTestJobTests
{
    [TestMethod]
    [DataRow("default", new string[0], new[] { "windows-2025", "macos-26" })]
    [DataRow("desktop", new[] { "--platforms", "desktop" }, new[] { "windows-2025", "macos-26" })]
    [DataRow("windows", new[] { "--platforms", "windows" }, new[] { "windows-2025" })]
    [DataRow("mobile", new[] { "--platforms", "android", "--platforms", "ios" }, new string[0])]
    [DataRow("nosecrets", new[] { "--secret-store", "false" }, new string[0])]
    [DataRow("notests", new[] { "--tests", "false" }, new string[0])]
    public void Ci_TestsTheTokenStorageOnlyWhereTheAppHasOne(string scenario, string[] options, string[] runners)
    {
        var app = TemplateFixture.Generate($"platformtests-{scenario}", "App1", options);
        YamlStream ci = [];
        ci.Load(new StringReader(app.Read(".github/workflows/ci.yml")));

        var jobs = (YamlMappingNode)ci.Documents[0].RootNode["jobs"];

        jobs.Children.ContainsKey("test").Should().Be(app.Exists("tests/App1.Core.Tests"), "its name can be a required check");
        jobs.Children.ContainsKey("test-platforms").Should().Be(runners.Length > 0);
        if (runners.Length > 0)
        {
            var job = jobs["test-platforms"];
            ((YamlSequenceNode)job["strategy"]["matrix"]["os"]).Select(os => os.ToString()).Should().Equal(runners);
            app.Read(".github/workflows/ci.yml").Should().Contain("> src/App1.Core/App1.Core.csproj.user");
        }
    }
}
