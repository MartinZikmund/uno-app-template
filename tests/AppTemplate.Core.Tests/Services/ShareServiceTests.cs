using AppTemplate.Core.Services;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.Tests.Services;

[TestClass]
public class ShareServiceTests
{
    private readonly FakeSharePlatform _platform = new();
    private readonly RecordingLogger _logger = new();

    [TestMethod]
    public async Task ShareAsync_ShareSheet_OpensItWithTheLink()
    {
        var result = await CreateService().ShareAsync("Uno Platform", "https://platform.uno/");

        result.Should().Be(ShareResult.Opened);
        _platform.Shared.Should().Be(new ShareContent("Uno Platform", "https://platform.uno/", new Uri("https://platform.uno/")));
        _platform.Copied.Should().BeNull();
    }

    [TestMethod]
    public async Task ShareTextAsync_ShareSheet_OpensItWithTheText()
    {
        var result = await CreateService().ShareTextAsync("Groceries", "Milk, eggs");

        result.Should().Be(ShareResult.Opened);
        _platform.Shared.Should().Be(new ShareContent("Groceries", "Milk, eggs", Link: null));
        _platform.Copied.Should().BeNull();
    }

    [TestMethod]
    public async Task ShareAsync_NoShareSheet_CopiesTheLink()
    {
        _platform.HasShareSheet = false;

        var result = await CreateService().ShareAsync("Uno Platform", "https://platform.uno/");

        result.Should().Be(ShareResult.Copied);
        _platform.Copied.Should().Be("https://platform.uno/");
        _logger.Warnings.Should().BeEmpty("a platform without a share sheet isn't a problem");
    }

    [TestMethod]
    public async Task ShareTextAsync_NoShareSheet_CopiesTheText()
    {
        _platform.HasShareSheet = false;

        var result = await CreateService().ShareTextAsync("Groceries", "Milk, eggs");

        result.Should().Be(ShareResult.Copied);
        _platform.Copied.Should().Be("Milk, eggs");
    }

    [TestMethod]
    public async Task ShareTextAsync_ShareSheetThrows_CopiesTheTextAndWarns()
    {
        _platform.ShareSheetError = new NotSupportedException();

        var result = await CreateService().ShareTextAsync("Groceries", "Milk, eggs");

        result.Should().Be(ShareResult.Copied);
        _platform.Copied.Should().Be("Milk, eggs");
        _logger.Warnings.Should().ContainSingle();
    }

    [TestMethod]
    public async Task ShareTextAsync_NeitherShareSheetNorClipboard_Fails()
    {
        _platform.HasShareSheet = false;
        _platform.HasClipboard = false;

        var result = await CreateService().ShareTextAsync("Groceries", "Milk, eggs");

        result.Should().Be(ShareResult.Failed);
    }

    [TestMethod]
    public async Task ShareTextAsync_ClipboardThrows_FailsAndWarns()
    {
        _platform.HasShareSheet = false;
        _platform.ClipboardError = new InvalidOperationException();

        var result = await CreateService().ShareTextAsync("Groceries", "Milk, eggs");

        result.Should().Be(ShareResult.Failed);
        _logger.Warnings.Should().ContainSingle();
    }

    [TestMethod]
    [DataRow("docs")]
    [DataRow("/docs")]
    [DataRow("file:///docs", DisplayName = "What Android, iOS, macOS and Linux make of /docs")]
    public async Task ShareAsync_NotAnAbsoluteLink_ThrowsBeforeSharingAnything(string uri)
    {
        var service = CreateService();

        await service.Awaiting(s => s.ShareAsync("Uno Platform", uri)).Should().ThrowAsync<UriFormatException>();

        _platform.Shared.Should().BeNull();
        _platform.Copied.Should().BeNull();
    }

    private ShareService CreateService() => new(_platform, _logger);

    private sealed class FakeSharePlatform : ISharePlatform
    {
        public bool HasShareSheet { get; set; } = true;

        public bool HasClipboard { get; set; } = true;

        public Exception? ShareSheetError { get; set; }

        public Exception? ClipboardError { get; set; }

        public ShareContent? Shared { get; private set; }

        public string? Copied { get; private set; }

        public bool TryOpenShareSheet(ShareContent content)
        {
            if (ShareSheetError is not null)
            {
                throw ShareSheetError;
            }

            if (HasShareSheet)
            {
                Shared = content;
            }

            return HasShareSheet;
        }

        public bool TryCopy(string text)
        {
            if (ClipboardError is not null)
            {
                throw ClipboardError;
            }

            if (HasClipboard)
            {
                Copied = text;
            }

            return HasClipboard;
        }
    }

    private sealed class RecordingLogger : ILogger<ShareService>
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }
}
