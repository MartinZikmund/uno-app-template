using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// MSBuild cuts the value of a <c>-p:</c> option at a comma or a semicolon, and its error prints the rest. For a secret,
/// that's a part of it in a public log. It reads the environment as properties too, and leaves those alone.
/// </summary>
[TestClass]
public partial class SigningNamesTests
{
    [TestMethod]
    public void MSBuildOptions_HoldNoSecretsVariablesOrSigningNames()
    {
        var options = new[] { ".github", "build" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(TemplateFixture.RepoRoot, folder), "*", SearchOption.AllDirectories))
            .SelectMany(file => MSBuildOption().Matches(File.ReadAllText(file)))
            .Select(match => match.Value.TrimEnd())
            .ToList();
        options.Should().Contain(option => option.Contains("AndroidSigningKeyStore"), "the pattern has to keep finding them");

        options.Where(option => Private().IsMatch(option)).Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("ios", "CodesignKey", "APPLE_CODESIGN_KEY")]
    [DataRow("tvos", "CodesignKey", "APPLE_CODESIGN_KEY")]
    [DataRow("android", "AndroidSigningKeyAlias", "ANDROID_KEY_ALIAS")]
    [DataRow("android", "AndroidSigningKeyPass", "ANDROID_KEY_PASSWORD")]
    [DataRow("android", "AndroidSigningStorePass", "ANDROID_STORE_PASSWORD")]
    public void SignedBuild_GetsItsSigningNamesFromTheEnvironment(string platform, string property, string secret)
        => SignedBuild(platform).Should().MatchRegex($$$"""\n        env:\n(          .+\n)*          {{{property}}}: \$\{\{ secrets\.{{{secret}}} \}\}\n""");

    /// <summary>main and a release have different profiles, so the build can't look for a name that somebody typed in once.</summary>
    [TestMethod]
    [DataRow("ios")]
    [DataRow("tvos")]
    public void SignedBuild_UsesTheProfileThatWasJustInstalled(string platform)
    {
        var installed = InstalledProfile().Match(Workflow(platform)).Groups["name"].Value;

        installed.Should().NotBeEmpty();
        SignedBuild(platform).Should().EndWith($" -p:CodesignProvision={installed}");
    }

    /// <summary>The build takes both from the profile itself.</summary>
    [TestMethod]
    [DataRow("PROVISIONING_PROFILE_NAME")]
    [DataRow("APPLE_TEAM_ID")]
    public void NothingAsksForWhatIsInTheProfile(string setting)
        => new[] { ".github", "docs" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(TemplateFixture.RepoRoot, folder), "*", SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(TemplateFixture.RepoRoot, file).Replace('\\', '/'))
            .Where(file => !file.StartsWith("docs/upgrades/", StringComparison.Ordinal) && !file.StartsWith("docs/superpowers/", StringComparison.Ordinal))
            .Where(file => File.ReadAllText(Path.Combine(TemplateFixture.RepoRoot, file)).Contains(setting))
            .Should().BeEmpty();

    [TestMethod]
    [DataRow("UnoSignAppBundle", "CodesignKey=\"$CODESIGN_KEY\"")]
    [DataRow("UnoPackageAppBundle", "PackageSigningKey=\"$INSTALLER_KEY\"")]
    public void MacAppStorePackage_GetsItsSigningNamesFromTheEnvironment(string target, string variable)
        => File.ReadAllText(Path.Combine(TemplateFixture.RepoRoot, "build", "macos", "package-app-store.sh"))
            .Should().Contain($"\n{variable} dotnet msbuild \"$PROJECT\" -t:{target} ");

    private static string SignedBuild(string platform)
        => Workflow(platform).Split("\n\n").Single(step => step.Contains("(signed)") || step.Contains("Build signed"));

    private static string Workflow(string platform)
        => File.ReadAllText(Path.Combine(TemplateFixture.RepoRoot, ".github", "workflows", $"_build-{platform}.yml")).ReplaceLineEndings("\n");

    [GeneratedRegex("""-p:\w+=.*""")]
    private static partial Regex MSBuildOption();

    [GeneratedRegex("""Provisioning\\ Profiles/(?<name>.+)\.mobileprovision""")]
    private static partial Regex InstalledProfile();

    [GeneratedRegex("""^-p:((CodesignKey|PackageSigningKey|AndroidSigning(KeyAlias|KeyPass|StorePass))=|\w+=["']?\$\{\{ *(secrets|vars)\.)""")]
    private static partial Regex Private();
}
