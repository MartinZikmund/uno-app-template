using System.Buffers;
using Microsoft.Extensions.Logging;
using Windows.Storage.Pickers;

namespace AppTemplate.Core.Services;

public sealed class FilePickerService(IFilePickerPlatform platform, ILogger<FilePickerService> logger) : IFilePickerService
{
    private const string AnyFile = "*";

    // Windows allows the fewest characters, and files travel between systems.
    private static readonly SearchValues<char> _invalidNameCharacters = SearchValues.Create("<>:\"/\\|?*");

    private bool _isDialogOpen;

    public bool CanOpen => platform.CanOpen;

    public bool CanSave => platform.CanSave;

    public async Task<PickedFile?> PickFileAsync(string[] extensions, PickerLocationId startLocation) =>
        (await OpenAsync(extensions, startLocation, allowMultiple: false)).FirstOrDefault();

    public Task<IReadOnlyList<PickedFile>> PickFilesAsync(string[] extensions, PickerLocationId startLocation) =>
        OpenAsync(extensions, startLocation, allowMultiple: true);

    public async Task<bool> SaveFileAsync(string suggestedName, string extension, string typeName, Stream content)
    {
        ThrowIfInvalid(extension);
        var name = CleanName(suggestedName, extension) is { Length: > 0 } cleanName ? cleanName : CleanName(typeName, extension);
        return await ShowDialogAsync(CanSave, () => platform.SaveAsync(name, extension, typeName, content), whenCancelled: false);
    }

    private async Task<IReadOnlyList<PickedFile>> OpenAsync(string[] extensions, PickerLocationId startLocation, bool allowMultiple)
    {
        foreach (var extension in extensions)
        {
            ThrowIfInvalid(extension);
        }

        return await ShowDialogAsync(
            CanOpen,
            () => platform.OpenAsync(extensions is [] ? [AnyFile] : extensions, startLocation, allowMultiple),
            whenCancelled: []);
    }

    private async Task<T> ShowDialogAsync<T>(bool isSupported, Func<Task<T>> show, T whenCancelled)
    {
        if (!isSupported)
        {
            logger.LogWarning("This platform has no such file dialog, so nothing happens. See docs/user-files.md.");
            return whenCancelled;
        }

        // A double tap. On Android and iOS, a second dialog would leave one of the two calls waiting forever.
        if (_isDialogOpen)
        {
            return whenCancelled;
        }

        _isDialogOpen = true;
        try
        {
            return await show();
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    // Each platform rejects different ones, or takes them and then offers no files.
    private static void ThrowIfInvalid(string extension)
    {
        if (extension is not ['.', _, ..] || extension.AsSpan(1).ContainsAny(_invalidNameCharacters))
        {
            throw new ArgumentException($"A file extension looks like \".json\", not \"{extension}\".", nameof(extension));
        }
    }

    private static string CleanName(string name, string extension)
    {
        if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^extension.Length];
        }

        // Windows drops dots and spaces at the end.
        return string.Concat(name.Select(c => char.IsControl(c) || _invalidNameCharacters.Contains(c) ? '_' : c)).Trim(' ', '.');
    }
}
