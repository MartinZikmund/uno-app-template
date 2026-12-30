using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using AppTemplate.Core.Navigation;

namespace AppTemplate.Services.Navigation;

/// <summary>
/// The history of the browser tab. See docs/browser-back.md.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed partial class BrowserHistory : IBrowserHistory
{
    private readonly JSObject _history = JSHost.GlobalThis.GetPropertyAsJSObject("history")!;

    private BrowserHistory()
    {
    }

    // The browser keeps the number with the entry, also after a reload. The one the app started with has none.
    public int Position => _history.GetTypeOfProperty("state") == "number" ? _history.GetPropertyAsInt32("state") : 0;

    public static BrowserBack Connect()
    {
        BrowserHistory history = new();
        BrowserBack back = new(history, () => RequestBack());
        AddEventListener("popstate", e =>
        {
            e.Dispose();
            back.OnMoved(history.Position);
        });
        return back;
    }

    public void Add(int position) => PushState(position, "");

    public void Go(int steps) => GoInHistory(steps);

    [JSImport("globalThis.addEventListener")]
    private static partial void AddEventListener(string type, [JSMarshalAs<JSType.Function<JSType.Object>>] Action<JSObject> listener);

    [JSImport("globalThis.history.pushState")]
    private static partial void PushState(int state, string unused);

    [JSImport("globalThis.history.go")]
    private static partial void GoInHistory(int steps);

    // What Uno calls for its own AppViewBackButtonVisibility. It closes an open dialog or menu, or raises BackRequested.
    [JSImport("globalThis.DotnetExports.Uno.Windows.UI.Core.SystemNavigationManager.DispatchBackRequest")]
    private static partial bool RequestBack();
}
