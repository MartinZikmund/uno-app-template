namespace AppTemplate.Core.Infrastructure;

/// <summary>What the user reads when the app can't start.</summary>
public static class StartupFailure
{
    // A failed service registration lists every service it affects, and the message has to fit on the screen.
    public const int MaxReasonLength = 300;

    /// <summary>In English only, because the translations may be what failed to load.</summary>
    /// <param name="appName">Can be empty. On the web, the package has no name.</param>
    /// <param name="logFolder">Null where the user can't open the log, or if there is none.</param>
    public static string Describe(string appName, Exception exception, string? logFolder)
    {
        var reason = exception.Message.Trim();
        if (reason.Length > MaxReasonLength)
        {
            reason = $"{reason.AsSpan(0, MaxReasonLength).TrimEnd()}…";
        }

        string?[] parts =
        [
            $"{(string.IsNullOrWhiteSpace(appName) ? "The app" : appName)} couldn't start.",
            reason,
            string.IsNullOrEmpty(logFolder) ? null : $"The log has the details:{Environment.NewLine}{logFolder}",
        ];

        return string.Join(
            Environment.NewLine + Environment.NewLine,
            parts.Where(part => !string.IsNullOrEmpty(part)));
    }
}
