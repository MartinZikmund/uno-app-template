using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class SecretStoreTests
{
    [TestMethod]
    public void SecretStoreOff_LeavesNothingBehind()
    {
        var app = TemplateFixture.Generate("secrets-off", "App1", "--secret-store", "false");

        string[] sharedFiles =
        [
            "src/Directory.Packages.props",
            "src/App1/App.xaml.cs",
            "src/App1/App1.csproj",
            "src/App1.Core/App1.Core.csproj",
            "docs/README.md",
        ];
        foreach (var file in sharedFiles)
        {
            app.Read(file).Should().NotContainAny(["SecretStore", "ProtectedData", "secret-store", "keychain-access-groups"], file);
        }

        app.AllFiles().Should().NotContain(file => file.Contains("/Secrets/") || file.EndsWith("secret-store.md"));
    }

    [TestMethod]
    [DataRow("android", false, false)]
    [DataRow("ios", false, false)]
    [DataRow("windows", true, false)]
    [DataRow("desktop", true, true)]
    public void Platform_GetsOnlyTheStoresItUses(string platform, bool protectedFiles, bool keychain)
    {
        var app = TemplateFixture.Generate($"secrets-{platform}", "App1", "--platforms", platform);

        foreach (var (type, expected) in new[] { ("ProtectedFileSecretStore", protectedFiles), ("KeychainSecretStore", keychain) })
        {
            app.Exists($"src/App1.Core/Services/Secrets/{type}.cs").Should().Be(expected, type);
            app.Exists($"tests/App1.Core.Tests/Services/Secrets/{type}Tests.cs").Should().Be(expected, type);
        }

        app.Exists("src/App1.Core/Services/Secrets/MemorySecretStore.cs").Should().BeTrue();
        app.Read("src/App1.Core/App1.Core.csproj").Contains("ProtectedData").Should().Be(protectedFiles);
        app.Read("src/Directory.Packages.props").Contains("ProtectedData").Should().Be(protectedFiles);
        app.Read("src/App1/App1.csproj").Contains("keychain-access-groups").Should().Be(platform == "ios");
    }
}
