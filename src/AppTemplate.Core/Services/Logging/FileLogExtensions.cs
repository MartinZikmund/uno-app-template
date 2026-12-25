using Microsoft.Extensions.Logging;
using Serilog.Extensions.Logging;

namespace AppTemplate.Services.Logging;

public static class FileLogExtensions
{
    // Not AddSerilog: it adds a "Trace and up" filter for itself that overrides the host's levels.
    public static ILoggingBuilder AddFileLog(this ILoggingBuilder builder, Serilog.ILogger logger) =>
        builder.AddProvider(new SerilogLoggerProvider(logger, dispose: false));
}
