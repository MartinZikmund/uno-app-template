using AppTemplate.Core.Services.Secrets;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services.Secrets;

[TestClass]
public class SecretStoreBaseTests
{
    private const string Value = "test-token";

    [TestMethod]
    public async Task SystemFailure_ReachesTheCallerWithoutTheSecret()
    {
        BrokenStore store = new();

        Func<Task>[] calls = [() => store.GetAsync("token"), () => store.SetAsync("token", Value), () => store.RemoveAsync("token")];
        foreach (var call in calls)
        {
            var failure = (await call.Should().ThrowAsync<SecretStoreException>()).Which;

            failure.Message.Should().Contain("'token'");
            failure.InnerException.Should().BeOfType<IOException>();
            failure.ToString().Should().NotContain(Value);
        }
    }

    [TestMethod]
    public async Task SystemFailure_DoesNotBlockTheNextCall()
    {
        BrokenStore store = new();
        await store.Invoking(s => s.GetAsync("token")).Should().ThrowAsync<SecretStoreException>();

        store.IsBroken = false;

        (await store.GetAsync("token")).Should().BeNull();
    }

    [TestMethod]
    public async Task Calls_ReachTheSystemOneAtATimeAndInOrder()
    {
        SlowStore store = new();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => store.SetAsync($"{i}", Value)));

        store.MostAtOnce.Should().Be(1);
        store.Names.Should().Equal(Enumerable.Range(0, 20).Select(i => $"{i}"));
    }

    [TestMethod]
    public async Task EmptyNameOrValue_IsRefused()
    {
        MemorySecretStore store = new();

        await store.Invoking(s => s.GetAsync("")).Should().ThrowAsync<ArgumentException>();
        await store.Invoking(s => s.SetAsync("", Value)).Should().ThrowAsync<ArgumentException>();
        await store.Invoking(s => s.SetAsync("token", "")).Should().ThrowAsync<ArgumentException>();
        await store.Invoking(s => s.RemoveAsync("")).Should().ThrowAsync<ArgumentException>();
    }

    private sealed class BrokenStore : SecretStoreBase
    {
        public bool IsBroken { get; set; } = true;

        protected override string? Read(string name) => IsBroken ? throw new IOException("Disk error") : null;

        protected override void Write(string name, string value) => throw new IOException("Disk error");

        protected override void Delete(string name) => throw new IOException("Disk error");
    }

    private sealed class SlowStore : SecretStoreBase
    {
        private int _running;

        public int MostAtOnce { get; private set; }

        public List<string> Names { get; } = [];

        protected override string? Read(string name) => null;

        protected override void Write(string name, string value)
        {
            MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _running));
            Names.Add(name);
            Thread.Sleep(5);
            Interlocked.Decrement(ref _running);
        }

        protected override void Delete(string name)
        {
        }
    }
}
