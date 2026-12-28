using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>A platform's build settings have to come with that platform, whichever others the app has.</summary>
[TestClass]
public class PlatformSettingsTests
{
    [TestMethod]
    [DataRow("android", new[] { "--platforms", "android" }, true)]
    [DataRow("android-windows", new[] { "--platforms", "android", "--platforms", "windows" }, true)]
    [DataRow("windows", new[] { "--platforms", "windows" }, false)]
    public void PartialReadyToRun_ComesWithAndroid(string scenario, string[] options, bool expected)
    {
        var app = TemplateFixture.Generate($"r2r-{scenario}", "App1", options);

        // Without it, the Android download is 16 MB larger, and no build says so.
        app.Read("src/App1/App1.csproj").Contains(";--partial</PublishReadyToRunCrossgen2ExtraArgs>").Should().Be(expected);
    }
}
