using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// The signing check is shared by three workflows and the simulator start by two, so each has to stay as long as one of
/// them needs it, and go with the last one.
/// </summary>
[TestClass]
public class AppleWorkflowTests
{
    private static readonly string[] _signingCheck = [".github/scripts/signing_check.py", ".github/scripts/test_signing_check.py"];
    private static readonly string[] _simulator = [".github/actions/start-in-simulator/action.yml", ".github/actions/select-xcode/action.yml"];

    [TestMethod]
    [DataRow("ios", new[] { "--platforms", "ios" }, true, true)]
    [DataRow("tvos", new[] { "--platforms", "tvos" }, true, true)]
    [DataRow("mac", new[] { "--platforms", "desktop" }, true, false)]
    [DataRow("none", new[] { "--platforms", "desktop", "--mac-app-store", "false" }, false, false)]
    public void SharedAppleFiles_StayWhileSomethingUsesThem(string scenario, string[] options, bool signingCheck, bool simulator)
    {
        var app = TemplateFixture.Generate($"apple-{scenario}", "App1", options);

        foreach (var file in _signingCheck)
        {
            app.Exists(file).Should().Be(signingCheck, file);
        }

        foreach (var file in _simulator)
        {
            app.Exists(file).Should().Be(simulator, file);
        }
    }

    [TestMethod]
    public void PackagingOff_RemovesThem()
    {
        var app = TemplateFixture.Generate("apple-nopackaging", "App1", "--packaging", "false");

        app.Exists(".github/actions/start-in-simulator").Should().BeFalse();
        app.Exists(".github/scripts/signing_check.py").Should().BeFalse();
    }

    [TestMethod]
    [DataRow("ios", "iossimulator-arm64")]
    [DataRow("tvos", "tvossimulator-arm64")]
    public void SimulatorStart_LooksWhereTheAppIsBuilt(string platform, string runtime)
    {
        var app = TemplateFixture.Generate($"apple-folder-{platform}", "App1", "--platforms", platform);

        app.Read($".github/workflows/_build-{platform}.yml").Should()
            .Contain($"app-folder: src/App1/bin/Release/${{{{ env.TFM }}}}/{runtime}").And
            .Contain($"-p:RuntimeIdentifier={runtime}");
    }

    [TestMethod]
    public void TvosOff_LeavesItOutOfTheSigningAndSimulatorDocs()
    {
        var docs = TemplateFixture.Generate("apple-docs", "App1", "--platforms", "ios").Read("docs/release-pipeline.md");

        docs[docs.IndexOf("## Apple signing files", StringComparison.Ordinal)..docs.IndexOf("## Switching heads off", StringComparison.Ordinal)]
            .Should().Contain("in a simulator").And.NotContain("tvOS").And.NotContain("Apple TV");
    }

    /// <summary>
    /// With an entitlement in the app, such as push, the SDK wants a development certificate and a profile for a
    /// simulator build too, and CI has neither.
    /// </summary>
    [TestMethod]
    [DataRow("ios", "iossimulator-arm64")]
    [DataRow("tvos", "tvossimulator-arm64")]
    public void SimulatorBuild_NeedsNoProfile(string platform, string runtime)
    {
        BuildStep(platform, runtime).Should().Contain("-p:CodesignRequireProvisioningProfile=false");
    }

    /// <summary>Without a profile, the SDK reports every entitlement of a device build as an error.</summary>
    [TestMethod]
    public void UnsignedDeviceBuild_AllowsEntitlements()
        => BuildStep("tvos", "tvos-arm64").Should().Contain("-p:ValidateEntitlements=disable");

    private static string BuildStep(string platform, string runtime)
        => File.ReadAllText(Path.Combine(TemplateFixture.RepoRoot, ".github", "workflows", $"_build-{platform}.yml"))
            .ReplaceLineEndings("\n").Split("\n\n").Single(step => step.Contains($"-p:RuntimeIdentifier={runtime}"));
}
