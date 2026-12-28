using System.Runtime.InteropServices;
using System.Xml.Linq;
using AwesomeAssertions;
using MZikmund.UnoApp.Cli;

namespace Template.GenerationTests;

/// <summary>What the tool and the wizard say to run next has to run as it is.</summary>
[TestClass]
public class FirstBuildTests
{
    private const string _all = "android;ios;tvos;windows10.0.26100;desktop;browserwasm";

    [TestMethod]
    [DataRow(_all, "WINDOWS", "desktop")]
    [DataRow(_all, "OSX", "desktop")]
    [DataRow(_all, "LINUX", "desktop")]
    [DataRow("android;windows10.0.26100;browserwasm", "WINDOWS", "windows10.0.26100")]
    [DataRow("android;windows10.0.26100;browserwasm", "LINUX", "browserwasm")]
    [DataRow("android;ios;tvos", "OSX", "ios")]
    [DataRow("android;ios;tvos", "WINDOWS", "android")]
    [DataRow("ios;tvos", "WINDOWS", null)]
    [DataRow("windows10.0.26100", "OSX", null)]
    public void PickFramework_TakesWhatTheComputerCanBuild(string platforms, string computer, string? expected)
    {
        var frameworks = string.Join(";\n", platforms.Split(';').Select(platform => $"net99.0-{platform}"));
        XDocument project = new(new XElement("Project", new XElement("PropertyGroup", new XElement("TargetFrameworks", $"\n{frameworks};\n"))));

        FirstBuild.PickFramework(project, OSPlatform.Create(computer)).Should().Be(expected is null ? null : $"net99.0-{expected}");
    }

    [TestMethod]
    public void New_EndsWithACommandThatRuns()
    {
        var app = Path.Combine(TemplateFixture.WorkRoot, "first build");

        var output = TemplateFixture.Run(
            "dotnet",
            [Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll"), "new", "ContosoNotes", "-o", app, "--yes", "--no-git",
                "--platforms", "android,wasm", "--template-source", TemplateFixture.PackagePath],
            TemplateFixture.WorkRoot);

        var project = Path.Combine(app, "src", "ContosoNotes", "ContosoNotes.csproj");
        var framework = XDocument.Load(project).Descendants("TargetFrameworks").Single().Value
            .Split(';', StringSplitOptions.TrimEntries)
            .Single(value => value.EndsWith("-browserwasm", StringComparison.Ordinal));
        output.TrimEnd().Should().EndWith($"Next: dotnet build \"{project}\" -f {framework}");
    }
}
