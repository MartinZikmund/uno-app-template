using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>Publishing an app means having its signing keys at hand, and <c>git add .</c> must never pick one up.</summary>
[TestClass]
public partial class SecretFilesTests
{
    /// <summary>Files the docs have people create or download without naming them in a command.</summary>
    private static readonly string[] _otherSecrets =
    [
        "upload.jks", "devcert.pfx", "AuthKey_ABC1234567.p8", "SubscriptionKey_ABC1234567.p8", "distribution.key",
        "contoso.2026-12-28.private-key.pem", "google-play-key.json", "google-play-key-revenuecat.json",
        ".env", ".env.local", ".env.production", ".dev.vars", ".dev.vars.production",
    ];

    /// <summary>Files with similar names that are meant to be shared.</summary>
    private static readonly string[] _shared = [".env.example", ".dev.vars.example", "google-play-keywords.json"];

    [TestMethod]
    [DataRow("all", new string[0])]
    [DataRow("one", new[] { "--platforms", "desktop" })]
    public void GitAdd_FolderWithKeys_TakesEverythingButTheKeys(string scenario, string[] options)
    {
        var app = TemplateFixture.Generate($"secrets-{scenario}", "App1", options);
        string[] ownFiles = [.. app.AllFiles(), .. _shared];
        string[] secrets = [.. SecretsInCommands(), .. _otherSecrets];
        foreach (var file in secrets.SelectMany(s => new[] { s, $"fastlane/{s}" }).Concat(_shared))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(app.Path(file))!);
            File.WriteAllText(app.Path(file), "not-a-secret");
        }

        TemplateFixture.Run("git", ["init", "--quiet"], app.Root);
        TemplateFixture.Run("git", ["add", "."], app.Root);
        var added = TemplateFixture.Run("git", ["-c", "core.quotepath=off", "ls-files"], app.Root)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        added.Except(ownFiles).Should().Equal([], "git would publish these");
        ownFiles.Except(added).Should().Equal([], "an app needs these");
    }

    /// <summary>The files that the docs and workflows turn into a repository secret, or make from one.</summary>
    private static IReadOnlyList<string> SecretsInCommands()
    {
        var names = new[] { "docs", ".github" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(TemplateFixture.RepoRoot, folder), "*", SearchOption.AllDirectories))
            .SelectMany(file => SecretInCommand().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups["name"].Value)
            .Distinct()
            .ToList();
        names.Should().Contain(["upload.keystore", "dist.p12", "AppStore.provisionprofile"], "the pattern has to keep finding them");
        return names;
    }

    [GeneratedRegex("""(ReadAllBytes\("|base64 -i |pkcs12 -in |base64 (-d|--decode)[\s\\]*> .*?)(?<name>[\w-]+(\.[\w-]+)+)""")]
    private static partial Regex SecretInCommand();
}
