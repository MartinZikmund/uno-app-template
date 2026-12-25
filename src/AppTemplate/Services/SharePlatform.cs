#if !__TVOS__
using Windows.ApplicationModel.DataTransfer;
#endif

namespace AppTemplate.Services;

internal sealed class SharePlatform : ISharePlatform
{
#if __TVOS__
    // tvOS has neither a share sheet nor a clipboard.
    public bool TryOpenShareSheet(ShareContent content) => false;

    public bool TryCopy(string text) => false;
#else
    private readonly IWindowShellProvider _windowShellProvider;
    private ShareContent? _pending;

    public SharePlatform(IWindowShellProvider windowShellProvider)
        => _windowShellProvider = windowShellProvider;

    public bool TryOpenShareSheet(ShareContent content)
    {
        if (!DataTransferManager.IsSupported())
        {
            return false;
        }

#if HAS_UNO
        var manager = DataTransferManager.GetForCurrentView();
#else
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(_windowShellProvider.Window);
        var manager = DataTransferManagerInterop.GetForWindow(hwnd);
#endif
        _pending = content;

        // A sheet that never asked for its data leaves a handler behind.
        manager.DataRequested -= OnDataRequested;
        manager.DataRequested += OnDataRequested;
        try
        {
#if HAS_UNO
            DataTransferManager.ShowShareUI();
#else
            DataTransferManagerInterop.ShowShareUIForWindow(hwnd);
#endif
            return true;
        }
        catch
        {
            manager.DataRequested -= OnDataRequested;
            throw;
        }
    }

    public bool TryCopy(string text)
    {
        DataPackage package = new();
        package.SetText(text);
        Clipboard.SetContent(package);
        return true;
    }

    private void OnDataRequested(DataTransferManager sender, DataRequestedEventArgs args)
    {
        sender.DataRequested -= OnDataRequested;
        if (_pending is not { } content)
        {
            return;
        }

        _pending = null;
        args.Request.Data.Properties.Title = content.Title;
#if HAS_UNO
        // Uno sends both the text and the link, so the address would arrive twice. On Windows the target picks one.
        if (!content.TextRepeatsLink)
#endif
        {
            args.Request.Data.SetText(content.Text);
        }

        if (content.Link is not null)
        {
            args.Request.Data.SetWebLink(content.Link);
        }
    }
#endif
}
