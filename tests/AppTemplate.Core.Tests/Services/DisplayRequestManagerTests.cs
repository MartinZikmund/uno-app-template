using AppTemplate.Core.Services;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.Tests.Services;

[TestClass]
public class DisplayRequestManagerTests
{
    private readonly FakeDisplayWakeLock _wakeLock = new();
    private readonly RecordingLogger _logger = new();

    [TestMethod]
    public void RequestActive_FirstRequest_AcquiresTheWakeLock()
    {
        var manager = CreateManager();

        manager.RequestActive();

        _wakeLock.Calls.Should().Equal("acquire");
        _logger.Warnings.Should().BeEmpty();
    }

    [TestMethod]
    public void Dispose_NestedRequests_ReleasesTheWakeLockAfterTheLastOne()
    {
        var manager = CreateManager();
        var first = manager.RequestActive();
        var second = manager.RequestActive();

        first.Dispose();
        _wakeLock.Calls.Should().Equal("acquire");

        second.Dispose();
        _wakeLock.Calls.Should().Equal("acquire", "release");
    }

    [TestMethod]
    public void Dispose_SameRequestTwice_KeepsTheOtherOneActive()
    {
        var manager = CreateManager();
        var first = manager.RequestActive();
        manager.RequestActive();

        first.Dispose();
        first.Dispose();

        _wakeLock.Calls.Should().Equal("acquire");
    }

    [TestMethod]
    public void RequestActive_AfterTheLastRelease_AcquiresTheWakeLockAgain()
    {
        var manager = CreateManager();
        manager.RequestActive().Dispose();

        manager.RequestActive();

        _wakeLock.Calls.Should().Equal("acquire", "release", "acquire");
    }

    [TestMethod]
    public void Clear_NestedRequests_ReleasesTheWakeLockOnce()
    {
        var manager = CreateManager();
        manager.RequestActive();
        manager.RequestActive();

        manager.Clear();
        manager.Clear();

        _wakeLock.Calls.Should().Equal("acquire", "release");
    }

    [TestMethod]
    public void Clear_NoRequests_DoesNotTouchTheWakeLock()
    {
        CreateManager().Clear();

        _wakeLock.Calls.Should().BeEmpty();
    }

    [TestMethod]
    public void Dispose_RequestFromBeforeClear_KeepsTheNewOneActive()
    {
        var manager = CreateManager();
        var old = manager.RequestActive();
        manager.Clear();
        manager.RequestActive();

        old.Dispose();

        _wakeLock.Calls.Should().Equal("acquire", "release", "acquire");
    }

    [TestMethod]
    public void RequestActive_AcquireThrows_CountsNoRequest()
    {
        var manager = CreateManager();
        _wakeLock.Error = new InvalidOperationException();
        manager.Invoking(m => m.RequestActive()).Should().Throw<InvalidOperationException>();

        _wakeLock.Error = null;
        manager.RequestActive().Dispose();

        _wakeLock.Calls.Should().Equal("acquire", "release");
    }

    [TestMethod]
    public void RequestActive_ScreenCannotBeKeptOn_WarnsOnce()
    {
        var manager = CreateManager();
        _wakeLock.IsSupported = false;

        manager.RequestActive().Dispose();
        manager.RequestActive().Dispose();

        _logger.Warnings.Should().ContainSingle();
        _wakeLock.Calls.Should().BeEmpty("there is nothing to release");
    }

    private DisplayRequestManager CreateManager() => new(_wakeLock, _logger);

    private sealed class FakeDisplayWakeLock : IDisplayWakeLock
    {
        public List<string> Calls { get; } = [];

        public bool IsSupported { get; set; } = true;

        public Exception? Error { get; set; }

        public bool TryAcquire()
        {
            if (Error is not null)
            {
                throw Error;
            }

            if (IsSupported)
            {
                Calls.Add("acquire");
            }

            return IsSupported;
        }

        public void Release() => Calls.Add("release");
    }

    private sealed class RecordingLogger : ILogger<DisplayRequestManager>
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
