---
title: Keep tokens and passwords out of the debug HTTP log
impact: recommended
features: [http]
platforms: []
---

## Why

In Debug builds, `DebugHttpHandler` describes every failed API call in the log, at `Debug` level. It wrote all request
headers, the full address and the body, so access tokens, cookies, API keys and passwords ended up there in plain text.
Logs get pasted into issues and chats, and an app with
[file logging](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-25-file-logging.md) also
saves them to disk, so secrets don't belong in them.

It also read the request body a second time to log it, whatever the log level. If the body was a stream that can only be
read once, a failed upload ended in `InvalidOperationException: The stream was already consumed` instead of the server's
answer.

The handler now logs the method, the address without its query, the status code and the header names. Only headers on a
short list of safe ones show their value, so your app's own secret headers stay hidden too. The body is never read.

## Who is affected

Apps with `src/AppTemplate/Services/Http/DebugHttpHandler.cs`. Skip this if you deleted it.

The template's own log level is `Information`, which hides this output. If your app ever logged at `Debug` level and you
shared such a log, replace the tokens and passwords in it.

## Steps

1. Copy [HttpLogFormatter.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/Http/HttpLogFormatter.cs)
   to `src/AppTemplate.Core/Services/Http/`, and
   [its tests](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Services/Http/HttpLogFormatterTests.cs)
   to `tests/AppTemplate.Core.Tests/Services/Http/` if your app has the test project.

2. In `src/AppTemplate/Services/Http/DebugHttpHandler.cs`, add `using AppTemplate.Services.Http;` and replace the logging
   inside `if (!response.IsSuccessStatusCode)`. Before:

   ```csharp
   _logger.LogDebugMessage("Unsuccessful API Call");
   if (request.RequestUri is not null)
   {
       _logger.LogDebugMessage($"{request.RequestUri} ({request.Method})");
   }

   foreach ((var key, var values) in request.Headers.ToDictionary(x => x.Key, x => string.Join(", ", x.Value)))
   {
       _logger.LogDebugMessage($"{key}: {values}");
   }

   var content = request.Content is not null ? await request.Content.ReadAsStringAsync() : null;
   if (!string.IsNullOrEmpty(content))
   {
       _logger.LogDebugMessage(content);
   }
   ```

   After:

   ```csharp
   try
   {
       _logger.LogDebugMessage(HttpLogFormatter.DescribeFailure(request, response.StatusCode));
   }
   catch (Exception)
   {
       // A failed log entry must not fail the API call.
   }
   ```

3. Optional: if your app sends headers of its own that help with debugging and are safe to share, such as a request id,
   add their names to `_safeHeaders` in `HttpLogFormatter.cs`.

Paths are logged as they are. If one of your APIs takes a secret in the path, hide it in `DescribeAddress`.

## Verify

`dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj` passes. To see it in a log, set the minimum level
in `ConfigureLogging` to `LogLevel.Debug` and make a call that fails: `Authorization` shows as `***`.
