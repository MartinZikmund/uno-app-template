#if !HAS_UNO || __IOS__
using Windows.Services.Store;
#endif

namespace AppTemplate.Services.Rating;

/// <summary>
/// The store behind each head. Heads without one, and copies that didn't come from a store, offer nothing.
/// See docs/app-rating.md.
/// </summary>
internal sealed partial class StoreReview : IStoreReview
{
    private readonly AppConfig _config;
    private readonly IWindowShellProvider _windowShellProvider;

    public StoreReview(IOptions<AppConfig> config, IWindowShellProvider windowShellProvider)
    {
        _config = config.Value;
        _windowShellProvider = windowShellProvider;
    }

    // Nobody would see the prompt while the app is minimized or in the background.
    public bool CanPrompt => HasPrompt && _windowShellProvider.Window.Visible;

    public async Task<bool> OpenAsync(Uri page) => await Windows.System.Launcher.LaunchUriAsync(page);

#if !HAS_UNO
    // The Store can only rate what it installed.
    private static bool HasPrompt =>
        Windows.ApplicationModel.Package.Current.SignatureKind == Windows.ApplicationModel.PackageSignatureKind.Store;

    public Uri? ReviewPage => StoreReviewPage.ForMicrosoftStore(_config.MicrosoftStoreId);

    public async Task<bool> PromptAsync()
    {
        var store = StoreContext.GetDefault();
        WinRT.Interop.InitializeWithWindow.Initialize(
            store, WinRT.Interop.WindowNative.GetWindowHandle(_windowShellProvider.Window));
        var result = await store.RequestRateAndReviewAppAsync();
        return result.Status is StoreRateAndReviewStatus.Succeeded or StoreRateAndReviewStatus.CanceledByUser;
    }
#elif __IOS__
#if DEBUG
    // Development builds always show the prompt.
    private static bool HasPrompt => true;
#else
    // TestFlight never shows the prompt, so asking there would use up the tester's only one.
    private static bool HasPrompt =>
        Foundation.NSBundle.MainBundle.AppStoreReceiptUrl?.LastPathComponent != "sandboxReceipt";
#endif

    public Uri? ReviewPage => StoreReviewPage.ForAppStore(_config.AppStoreId);

    public async Task<bool> PromptAsync()
    {
        var result = await StoreContext.GetDefault().RequestRateAndReviewAppAsync();
        return result.Status == StoreRateAndReviewStatus.Succeeded;
    }
#elif !__ANDROID__
    private static bool HasPrompt => false;

    public Task<bool> PromptAsync() => Task.FromResult(false);

#if __DESKTOP__
    public Uri? ReviewPage => IsFromMacAppStore ? StoreReviewPage.ForAppStore(_config.AppStoreId) : null;

    // The App Store puts its receipt into the bundle when it installs the app.
    private static bool IsFromMacAppStore =>
        OperatingSystem.IsMacOS()
        && Path.GetDirectoryName(Environment.ProcessPath) is { } folder
        && File.Exists(Path.Combine(folder, "..", "_MASReceipt", "receipt"));
#else
    public Uri? ReviewPage => null;
#endif
#endif
}
