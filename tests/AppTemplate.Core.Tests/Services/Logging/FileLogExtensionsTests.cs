using AppTemplate.Services.Logging;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace AppTemplate.Core.Tests.Services.Logging;

[TestClass]
public class FileLogExtensionsTests
{
    [TestMethod]
    public void AddFileLog_KeepsTheHostsMinimumLevels()
    {
        CollectingSink sink = new();
        using var serilog = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        using var factory = LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Information)
            .AddFilter("Noisy", LogLevel.Warning)
            .AddFileLog(serilog));

        factory.CreateLogger("App").LogDebug("app debug");
        factory.CreateLogger("App").LogInformation("app information");
        factory.CreateLogger("Noisy.Framework").LogInformation("framework information");

        sink.Messages.Should().Equal("app information");
    }

    private sealed class CollectingSink : ILogEventSink
    {
        public List<string> Messages { get; } = [];

        public void Emit(LogEvent logEvent) => Messages.Add(logEvent.RenderMessage());
    }
}
