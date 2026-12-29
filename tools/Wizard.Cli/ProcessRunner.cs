using System.Diagnostics;
using System.Text;

namespace MZikmund.UnoApp.Cli;

/// <param name="StandardOutput">What to parse. Git's warnings go to stderr and must never be read as data.</param>
/// <param name="Output">Both streams together, for showing a person what went wrong.</param>
internal sealed record ProcessResult(int ExitCode, string StandardOutput, string Output)
{
    public bool Succeeded => ExitCode == 0;
}

internal static class ProcessRunner
{
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        ProcessStartInfo info = new(fileName)
        {
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        if (fileName == "git")
        {
            // Git writes names as UTF-8. Windows would read them with the console's code page.
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
        }

        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        foreach (var (key, value) in environment ?? new Dictionary<string, string>())
        {
            info.Environment[key] = value;
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {fileName}.");
        StringBuilder standardOutput = new();
        StringBuilder combined = new();
        process.OutputDataReceived += (_, e) =>
        {
            lock (combined)
            {
                standardOutput.AppendLine(e.Data);
                combined.AppendLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            lock (combined)
            {
                combined.AppendLine(e.Data);
            }
        };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();
        return new ProcessResult(process.ExitCode, standardOutput.ToString().Trim(), combined.ToString().Trim());
    }

    /// <returns>Standard output only.</returns>
    public static async Task<string> RunOrThrowAsync(
        string fileName,
        IEnumerable<string> arguments,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var list = arguments.ToList();
        var result = await RunAsync(fileName, list, workingDirectory, environment);
        if (!result.Succeeded)
        {
            throw new CliException($"{fileName} {string.Join(' ', list)} failed:\n{result.Output}");
        }

        return result.StandardOutput;
    }

    /// <returns>Standard output as it is. The other methods read it line by line, which loses the line endings.</returns>
    public static async Task<byte[]> ReadBytesOrThrowAsync(string fileName, string[] arguments, string workingDirectory)
    {
        ProcessStartInfo info = new(fileName, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {fileName}.");
        var error = process.StandardError.ReadToEndAsync();
        using MemoryStream output = new();
        await process.StandardOutput.BaseStream.CopyToAsync(output);
        await process.WaitForExitAsync();
        return process.ExitCode == 0
            ? output.ToArray()
            : throw new CliException($"{fileName} {string.Join(' ', arguments)} failed:\n{await error}");
    }
}

/// <summary>An error meant for the person at the keyboard: shown as a message, without a stack trace.</summary>
internal sealed class CliException(string message) : Exception(message);
