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
    // In an object, because Uno's SystemNavigationManager takes the bare states 0 and 1 for its own. This also keeps what a
    // script of the page has in there.
    private const string PositionKey = "appPosition";

    private const int TicksToSettle = 10;

    private readonly JSObject _history = JSHost.GlobalThis.GetPropertyAsJSObject("history")!;

    // Several ticks instead of a long one: none come while the app is busy, and Firefox reports a move only a while after that.
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private int _ticks;

    private BrowserHistory()
    {
    }

    // The browser keeps it with the entry, also after a reload.
    public int? Position
    {
        get
        {
            using var state = GetState();
            return state?.GetTypeOfProperty(PositionKey) == "number" ? state.GetPropertyAsInt32(PositionKey) : null;
        }
    }

    public static BrowserBack Connect()
    {
        BrowserHistory history = new();
        BrowserBack back = new(history, () => RequestBack());
        AddEventListener("popstate", e =>
        {
            e.Dispose();
            history._ticks = 0;
            back.OnMoved();
        });
        history._timer.Tick += (_, _) =>
        {
            if (++history._ticks >= TicksToSettle)
            {
                history._timer.Stop();
                back.OnSettled();
            }
        };
        return back;
    }

    public void SetPosition(int position)
    {
        using var state = GetState() ?? NewObject();
        state.SetProperty(PositionKey, position);
        ReplaceState(state, "");
    }

    public void Add(int position)
    {
        using var state = NewObject();
        state.SetProperty(PositionKey, position);
        PushState(state, "");
    }

    public void Go(int steps)
    {
        GoInHistory(steps);
        _ticks = 0;
        _timer.Start();
    }

    private JSObject? GetState() => _history.GetTypeOfProperty("state") == "object" ? _history.GetPropertyAsJSObject("state") : null;

    [JSImport("globalThis.Object")]
    private static partial JSObject NewObject();

    [JSImport("globalThis.addEventListener")]
    private static partial void AddEventListener(string type, [JSMarshalAs<JSType.Function<JSType.Object>>] Action<JSObject> listener);

    // Without an address, the current one stays.
    [JSImport("globalThis.history.replaceState")]
    private static partial void ReplaceState(JSObject state, string unused);

    [JSImport("globalThis.history.pushState")]
    private static partial void PushState(JSObject state, string unused);

    [JSImport("globalThis.history.go")]
    private static partial void GoInHistory(int steps);

    // What Uno calls for its own AppViewBackButtonVisibility. It closes an open dialog or menu, or raises BackRequested.
    [JSImport("globalThis.DotnetExports.Uno.Windows.UI.Core.SystemNavigationManager.DispatchBackRequest")]
    private static partial bool RequestBack();
}
