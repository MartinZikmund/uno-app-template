using System.Text.Json;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// Runs the src/MobileLabels.targets that an app receives, which the template engine may have changed.
/// The projects stand in for the SDKs, so no workload is needed. Template.SelfTests covers the real iOS and tvOS SDKs.
/// </summary>
[TestClass]
public class MobileLabelsTests
{
    // The way back to Dev catches a label that only ever grows, or that stays from the last build.
    private static readonly (string Channel, string Name)[] _builds = [("Dev", "Contoso Dev"), ("Prod", "Contoso"), ("Dev", "Contoso Dev")];

    [TestMethod]
    [DataRow("ios", "iOS")]
    [DataRow("tvos", "tvOS")]
    public void Apple_GeneratedApp_BundlesTheNameOfItsChannel(string platform, string folder)
    {
        var app = TemplateFixture.Generate($"labels-{platform}", "Contoso", "--platforms", platform);
        var project = WriteProject(app, $"""
              <PropertyGroup>
                <TargetPlatformIdentifier>{platform}</TargetPlatformIdentifier>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
              </PropertyGroup>
              <ItemGroup>
                <BundleResource Include="Platforms/{folder}/Resources/**" Link="%(RecursiveDir)%(Filename)%(Extension)" />
              </ItemGroup>
              <Target Name="Build" DependsOnTargets="$(CollectBundleResourcesDependsOn)" />
            """);

        foreach (var (channel, name) in _builds)
        {
            var result = app.Path("bundle.json");
            Build(app, project, channel, "-getItem:BundleResource", $"-getResultOutputFile:{result}");

            using var json = JsonDocument.Parse(File.ReadAllText(result));
            var files = json.RootElement.GetProperty("Items").GetProperty("BundleResource").EnumerateArray()
                .Select(item => item.GetProperty("FullPath").GetString()!)
                .Where(file => Path.GetFileName(file) == "InfoPlist.strings")
                .ToList();
            files.Select(file => Path.GetFileName(Path.GetDirectoryName(file)))
                .Should().BeEquivalentTo(["en.lproj", "cs.lproj"], "the SDK drops both files when two have the same place in the bundle");
            files.Should().AllSatisfy(file => File.ReadAllText(file).Should().Contain($"\"CFBundleDisplayName\" = \"{name}\";", $"this is a {channel} build"));
        }
    }

    [TestMethod]
    public void Android_GeneratedApp_StagesTheNameOfItsChannel()
    {
        var app = TemplateFixture.Generate("labels-android", "Contoso", "--platforms", "android");
        var project = WriteProject(app, """
              <PropertyGroup>
                <TargetPlatformIdentifier>android</TargetPlatformIdentifier>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
              </PropertyGroup>
              <Target Name="_CompileResources" />
              <Target Name="Build" DependsOnTargets="_CompileResources" />
            """);

        foreach (var (channel, name) in _builds)
        {
            Build(app, project, channel);

            foreach (var folder in new[] { "values", "values-cs" })
            {
                app.Read($"src/Contoso/obj/res/{folder}/strings.xml")
                    .Should().Contain($"<string name=\"ApplicationName\">{name}</string>", $"this is a {channel} build");
            }
        }
    }

    // Has the app project's name, because the targets check it.
    private static string WriteProject(GeneratedApp app, string content)
    {
        var project = app.Path("src/Contoso/Contoso.proj");
        File.WriteAllText(project, $"""
            <Project>
            {content}
              <Import Project="../MobileLabels.targets" />
            </Project>
            """);
        return project;
    }

    private static void Build(GeneratedApp app, string project, string channel, params string[] arguments) =>
        TemplateFixture.Run("dotnet", ["msbuild", project, "-nologo", "-t:Build", $"-p:AppChannel={channel}", .. arguments], app.Root);
}
