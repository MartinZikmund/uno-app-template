using AppTemplate.Core.Services.Secrets;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services.Secrets;

/// <summary>What every store has to do. The value is made up, and stays out of the test names on purpose.</summary>
public abstract class SecretStoreContract
{
    protected const string Value = "test-token";

    protected abstract ISecretStore CreateStore();

    [TestMethod]
    public async Task GetAsync_NeverSaved_ReturnsNull() => (await CreateStore().GetAsync("missing")).Should().BeNull();

    [TestMethod]
    public async Task GetAsync_AfterSaving_ReturnsTheSecret()
    {
        var store = CreateStore();

        await store.SetAsync("token", Value);

        (await store.GetAsync("token")).Should().Be(Value);
        (await store.GetAsync("other")).Should().BeNull();
    }

    [TestMethod]
    public async Task SetAsync_Again_ReplacesTheSecret()
    {
        var store = CreateStore();
        await store.SetAsync("token", Value);

        // Longer than a password, and not only ASCII.
        var longer = string.Concat(Enumerable.Repeat("příliš-dlouhý-", 1000));
        await store.SetAsync("token", longer);

        (await store.GetAsync("token")).Should().Be(longer);
    }

    [TestMethod]
    public async Task RemoveAsync_LeavesTheOthersAlone()
    {
        var store = CreateStore();
        await store.SetAsync("token", Value);
        await store.SetAsync("other/name: *", Value);

        await store.RemoveAsync("token");
        await store.RemoveAsync("token");

        (await store.GetAsync("token")).Should().BeNull();
        (await store.GetAsync("other/name: *")).Should().Be(Value);
    }
}
