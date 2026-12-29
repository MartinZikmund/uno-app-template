namespace AppTemplate.Core.Services;

/// <summary>A file the user picked. There's no path, because Android and browsers have none.</summary>
/// <param name="Name">With the extension. Photos on a phone often get a made-up name.</param>
/// <param name="OpenReadAsync">Opens the file for reading. Dispose the stream when you're done.</param>
public sealed record PickedFile(string Name, Func<Task<Stream>> OpenReadAsync);
