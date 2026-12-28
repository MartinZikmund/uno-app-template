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
    public void For_BuildsWhatTheComputerCan(string platforms, string computer, string? expected)
    {
        var commands = Plan(platforms, computer).Commands;

        if (expected is null)
        {
            commands.Should().BeEmpty();
        }
        else
        {
            commands[^1].Should().Be($"dotnet build \"App.csproj\" -f net99.0-{expected}");
        }
    }

    // Without the workload of every platform the build ends in NETSDK1147, whichever one it's for.
    // The web needs its own only when it's what gets built.
    [TestMethod]
    [DataRow("desktop;android", "restore \"App.slnx\"")]
    [DataRow("desktop;ios", "restore \"App.slnx\"")]
    [DataRow("desktop;tvos", "restore \"App.slnx\"")]
    [DataRow("windows10.0.26100;desktop;browserwasm")]
    [DataRow("browserwasm", "install wasm-tools")]
    [DataRow("browserwasm;android", "restore \"App.slnx\"", "install wasm-tools")]
    public void For_InstallsTheWorkloadsFirst(string platforms, params string[] workloads)
    {
        foreach (var computer in new[] { "WINDOWS", "OSX", "LINUX" })
        {
            var plan = Plan(platforms, computer);

            plan.Commands.Take(plan.Commands.Count - 1).Should().Equal(workloads.Select(command => $"dotnet workload {command}"));
            (plan.Note is not null).Should().Be(workloads.Length > 0, "installing them can take administrator rights");
        }
    }

    [TestMethod]
    public void ReadFrameworks_TakesOnePerLine()
    {
        var project = XDocument.Parse("<Project><PropertyGroup><TargetFrameworks>\n  net99.0-ios;\n  net99.0-desktop;\n</TargetFrameworks></PropertyGroup></Project>");

        FirstBuild.ReadFrameworks(project).Should().Equal("net99.0-ios", "net99.0-desktop");
    }

    [TestMethod]
    public void New_EndsWithCommandsThatRun()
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
        var solution = Path.Combine(app, "src", "ContosoNotes.slnx");
        File.Exists(solution).Should().BeTrue();
        output.ReplaceLineEndings("\n").Should().Contain(
            $"\nNext:\n  dotnet workload restore \"{solution}\"\n  dotnet workload install wasm-tools\n  dotnet build \"{project}\" -f {framework}\n");
    }

    [TestMethod]
    public void TheWizard_GetsWhatTheToolPrints()
    {
        CreatedApp created = new("folder", "There's no first commit.", new(["dotnet build"], "It may ask."));

        var response = WizardServer.Describe("Contoso", created);

        response.Success.Should().BeTrue();
        response.NextCommands.Should().Equal("dotnet build");
        response.NextNote.Should().Be("It may ask.");
        response.Warning.Should().Be("There's no first commit.");
        response.Message.Should().NotContain("commit", "the warning has a place of its own");
    }

    private static FirstBuild Plan(string platforms, string computer) =>
        FirstBuild.For([.. platforms.Split(';').Select(platform => $"net99.0-{platform}")], "App.slnx", "App.csproj", OSPlatform.Create(computer));
}
