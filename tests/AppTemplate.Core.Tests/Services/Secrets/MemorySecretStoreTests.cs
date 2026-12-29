using AppTemplate.Core.Services.Secrets;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services.Secrets;

[TestClass]
public class MemorySecretStoreTests : SecretStoreContract
{
    protected override ISecretStore CreateStore() => new MemorySecretStore();

    [TestMethod]
    public async Task IsPersistent_SaysThatSecretsDoNotOutliveTheApp()
    {
        var store = CreateStore();
        await store.SetAsync("token", Value);

        store.IsPersistent.Should().BeFalse();
        (await CreateStore().GetAsync("token")).Should().BeNull();
    }
}
