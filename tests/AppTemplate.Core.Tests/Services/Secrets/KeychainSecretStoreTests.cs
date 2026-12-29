using System.Runtime.Versioning;
using AppTemplate.Core.Services.Secrets;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services.Secrets;

/// <summary>Uses the real keychain, under a name of its own for each test, and removes what it added.</summary>
[TestClass]
[OSCondition(OperatingSystems.OSX)]
[SupportedOSPlatform("macos")]
public sealed class KeychainSecretStoreTests : SecretStoreContract
{
    private readonly string _service = $"AppTemplate.Tests.{Guid.NewGuid():N}";

    protected override ISecretStore CreateStore() => new KeychainSecretStore(_service);

    [TestCleanup]
    public async Task RemoveEntries()
    {
        foreach (var name in new[] { "token", "other/name: *" })
        {
            await CreateStore().RemoveAsync(name);
        }
    }

    [TestMethod]
    public async Task Secret_IsThereAfterARestart()
    {
        await CreateStore().SetAsync("token", Value);

        var restarted = CreateStore();

        restarted.IsPersistent.Should().BeTrue();
        (await restarted.GetAsync("token")).Should().Be(Value);
    }

    [TestMethod]
    public async Task AnotherApp_HasItsOwnSecrets()
    {
        await CreateStore().SetAsync("token", Value);

        KeychainSecretStore other = new($"{_service}.dev");

        (await other.GetAsync("token")).Should().BeNull();
    }
}
