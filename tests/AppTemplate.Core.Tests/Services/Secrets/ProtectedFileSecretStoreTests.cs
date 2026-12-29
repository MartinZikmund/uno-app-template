using System.Runtime.Versioning;
using System.Text;
using AppTemplate.Core.Services.Secrets;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.Tests.Services.Secrets;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
[SupportedOSPlatform("windows")]
public sealed class ProtectedFileSecretStoreTests : SecretStoreContract, IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "AppTemplate.Tests", $"{Guid.NewGuid():N}");
    private readonly RecordingLogger _logger = new();

    protected override ISecretStore CreateStore() => new ProtectedFileSecretStore(_folder, _logger);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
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
    public async Task Files_ShowNeitherTheNameNorTheSecret()
    {
        await CreateStore().SetAsync("token", Value);

        var file = Directory.GetFiles(_folder).Should().ContainSingle().Subject;
        Path.GetFileName(file).Should().NotContain("token");
        var content = await File.ReadAllBytesAsync(file);
        Encoding.UTF8.GetString(content).Should().NotContain(Value);
        Encoding.Unicode.GetString(content).Should().NotContain(Value);
    }

    [TestMethod]
    public async Task GetAsync_FileThatWindowsCannotDecrypt_CountsAsMissing()
    {
        var store = CreateStore();
        await store.SetAsync("token", Value);
        await File.WriteAllBytesAsync(Directory.GetFiles(_folder).Single(), [1, 2, 3]);

        (await store.GetAsync("token")).Should().BeNull();
        _logger.Entries.Should().ContainSingle().Which.Should().StartWith("Warning").And.NotContain(_folder);

        await store.SetAsync("token", Value);
        (await store.GetAsync("token")).Should().Be(Value);
    }

    [TestMethod]
    public async Task TwoInstancesOfTheApp_NeverSeeHalfAFile()
    {
        var (first, second) = (CreateStore(), CreateStore());
        await first.SetAsync("token", Value);

        var writing = Task.Run(async () =>
        {
            for (var i = 0; i < 50; i++)
            {
                await first.SetAsync("token", Value);
            }
        });
        while (!writing.IsCompleted)
        {
            (await second.GetAsync("token")).Should().Be(Value);
        }

        await writing;
        _logger.Entries.Should().BeEmpty();
        Directory.GetFiles(_folder).Should().ContainSingle();
    }

    [TestMethod]
    public async Task AnotherFolder_HasItsOwnSecrets()
    {
        await CreateStore().SetAsync("token", Value);

        ProtectedFileSecretStore other = new(Path.Combine(_folder, "Dev"), _logger);

        (await other.GetAsync("token")).Should().BeNull();
    }

    private sealed class RecordingLogger : ILogger<ProtectedFileSecretStore>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add($"{logLevel}: {formatter(state, exception)} {exception}");
    }
}
