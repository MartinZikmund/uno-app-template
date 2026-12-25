using System.Diagnostics;
using System.Text.Json;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.MobileLabels;

/// <summary>Runs the real src/MobileLabels.targets in a throwaway project called AppTemplate.</summary>
[TestClass]
public class MobileLabelsTests
{
    private static readonly string _targets = Path.Combine(WizardTestData.RepoRoot, "src", "MobileLabels.targets");

    private DirectoryInfo _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("mobile-labels-");

    [TestCleanup]
    public void DeleteDirectory() => _directory.Delete(recursive: true);

    [TestMethod]
    public void Android_ChannelChangesInTheSameFolder_LabelFollows()
    {
        var project = CreateAndroidProject();

        foreach (var (channel, english, czech) in new[]
        {
            ("Dev", "My App Dev", "Moje aplikace Dev"),
            ("Prod", "My App", "Moje aplikace"),
            ("Dev", "My App Dev", "Moje aplikace Dev"),
        })
        {
            Build(project, channel).ExitCode.Should().Be(0);

            StagedAndroidLabel("values").Should().Contain($">{english}<", $"this is a {channel} build");
            StagedAndroidLabel("values-cs").Should().Contain($">{czech}<", $"this is a {channel} build");
        }
    }

    [TestMethod]
    public void Android_WorktreeBuild_AddsTheTag()
    {
        var project = CreateAndroidProject();

        Build(project, "Dev", "-p:_WorktreeIdentityAllowed=true", "-p:_WtShortTag=Iden");

        StagedAndroidLabel("values").Should().Contain(">My App Dev [Iden]<");
    }

    [TestMethod]
    [DataRow("Dev")]
    [DataRow("Prod")]
    public void Android_SdkDropsTheTargetWeHookInto_BuildFails(string channel)
    {
        var project = CreateAndroidProject(compileResourcesTarget: "_RenamedBySomeSdkUpdate");

        var result = Build(project, channel);

        result.ExitCode.Should().NotBe(0);
        result.Output.Should().Contain("display name was not set");
    }

    // The iOS SDK's own item collection, because its handling of duplicates is what broke this before.
    [TestMethod]
    [DataRow("ios", "iOS")]
    [DataRow("tvos", "tvOS")]
    public void Apple_ChannelChangesInTheSameFolder_BundledNamesFollow(string platform, string folder)
    {
        var project = CreateAppleProject(platform, folder);
        var lastWrite = DateTime.MinValue;

        foreach (var (channel, english, czech, shortName) in new[]
        {
            ("Dev", "My App Dev", "Moje aplikace Dev", "AppTmpl Dev"),
            ("Prod", "My App", "Moje aplikace", "MyApp"),
            ("Dev", "My App Dev", "Moje aplikace Dev", "AppTmpl Dev"),
        })
        {
            var bundled = CollectInfoPlistStrings(project, channel);

            bundled.Keys.Should().BeEquivalentTo("en.lproj/InfoPlist.strings", "cs.lproj/InfoPlist.strings");
            var file = bundled["en.lproj/InfoPlist.strings"];
            File.ReadAllText(file).Should().Contain($"\"CFBundleDisplayName\" = \"{english}\";").And.Contain($"\"CFBundleName\" = \"{shortName}\";");
            File.ReadAllText(bundled["cs.lproj/InfoPlist.strings"]).Should().Contain($"\"CFBundleDisplayName\" = \"{czech}\";");
            File.GetLastWriteTimeUtc(file).Should().BeAfter(lastWrite, "the SDK copies a file into the bundle only when it's newer than the one from the last build");
            lastWrite = File.GetLastWriteTimeUtc(file);
        }
    }

    private string CreateAndroidProject(string compileResourcesTarget = "_CompileResources")
    {
        WriteFile("Platforms/Android/Resources/values/Strings.xml", """<resources><string name="ApplicationName">My App</string></resources>""");
        WriteFile("Platforms/Android/Resources/values-cs/Strings.xml", """<resources><string name="ApplicationName">Moje aplikace</string></resources>""");

        // Stands in for the Android SDK, which stages a resource only when it's newer than the staged copy.
        return WriteFile("AppTemplate.proj", $"""
            <Project>
              <PropertyGroup>
                <TargetPlatformIdentifier>android</TargetPlatformIdentifier>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
              </PropertyGroup>
              <ItemGroup>
                <AndroidResource Include="Platforms/Android/Resources/**/Strings.xml" />
              </ItemGroup>
              <Target Name="StageResources" Inputs="@(AndroidResource)" Outputs="@(AndroidResource->'obj/res/%(RecursiveDir)strings.xml')">
                <Copy SourceFiles="@(AndroidResource)" DestinationFiles="@(AndroidResource->'obj/res/%(RecursiveDir)strings.xml')" />
              </Target>
              <Target Name="{compileResourcesTarget}" DependsOnTargets="StageResources" />
              <Target Name="Build" DependsOnTargets="{compileResourcesTarget}" />
              <Import Project="{_targets}" />
            </Project>
            """);
    }

    private string CreateAppleProject(string platform, string folder)
    {
        WriteFile($"Platforms/{folder}/Resources/en.lproj/InfoPlist.strings", "\"CFBundleDisplayName\" = \"My App\";\n\"CFBundleName\" = \"MyApp\";\n");
        WriteFile($"Platforms/{folder}/Resources/cs.lproj/InfoPlist.strings", "\"CFBundleDisplayName\" = \"Moje aplikace\";\n\"CFBundleName\" = \"MyApp\";\n");
        WriteFile("Directory.Build.targets", $"""<Project><Import Project="{_targets}" /></Project>""");

        // A library that ships its resources as they are is the one kind whose bundle items the SDK collects without a Mac.
        return WriteFile("AppTemplate.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net{Environment.Version.Major}.0-{platform}</TargetFramework>
                <BundleOriginalResources>true</BundleOriginalResources>
              </PropertyGroup>
              <ItemGroup>
                <BundleResource Include="Platforms\{folder}\Resources\**" Link="%(RecursiveDir)%(Filename)%(Extension)" />
              </ItemGroup>
            </Project>
            """);
    }

    private static (int ExitCode, string Output) Build(string project, string channel, params string[] arguments)
    {
        var (exitCode, output, error) = RunMSBuild(project, ["-t:Build", $"-p:AppChannel={channel}", .. arguments]);
        return (exitCode, output + error);
    }

    /// <summary>The InfoPlist.strings files the SDK would put in the app bundle: path in the bundle, then path on disk.</summary>
    private Dictionary<string, string> CollectInfoPlistStrings(string project, string channel)
    {
        var (exitCode, output, error) = RunMSBuild(project, ["-restore", "-t:_CollectBundleResources", "-getItem:_BundleResourceWithLogicalName", $"-p:AppChannel={channel}"]);
        if ((output + error).Contains("NETSDK1147", StringComparison.Ordinal) && Environment.GetEnvironmentVariable("CI") is null)
        {
            Assert.Inconclusive("The workload for this platform isn't installed here. CI has it.");
        }

        exitCode.Should().Be(0, output + error);
        using var json = JsonDocument.Parse(output);
        return json.RootElement.GetProperty("Items").GetProperty("_BundleResourceWithLogicalName").EnumerateArray()
            .Select(item => (Bundle: item.GetProperty("LogicalName").GetString()!.Replace('\\', '/'), Disk: item.GetProperty("FullPath").GetString()!))
            .Where(item => item.Bundle.EndsWith("InfoPlist.strings", StringComparison.Ordinal))
            .ToDictionary(item => item.Bundle, item => item.Disk);
    }

    private static (int ExitCode, string Output, string Error) RunMSBuild(string project, string[] arguments)
    {
        ProcessStartInfo startInfo = new("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(project),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[] { "msbuild", project, "-nologo", "-nodeReuse:false" }.Concat(arguments))
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error.Result);
    }

    private string StagedAndroidLabel(string folder) => File.ReadAllText(Path.Combine(_directory.FullName, "obj", "res", folder, "strings.xml"));

    private string WriteFile(string path, string content)
    {
        var file = Path.Combine(_directory.FullName, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return file;
    }
}
