# Keeping the screen on

Some pages are watched rather than touched: a timer, a recipe, a presentation. Ask `IDisplayRequestManager` to keep the
screen on while such a page is open, and dispose the request when it closes.

```csharp
using AppTemplate.Core.Services;

namespace AppTemplate.Core.ViewModels;

public partial class TimerViewModel(IDisplayRequestManager displayRequestManager) : ViewModelBase
{
    private IDisposable? _displayRequest;

    public override void OnNavigatedTo(object? parameter) => _displayRequest = displayRequestManager.RequestActive();

    public override void OnNavigatedFrom() => _displayRequest?.Dispose();
}
```

`TimerViewModel` is an example, not a type in this repo. If the request follows a selection or a setting, let
[`SerialDisposable`](./serial-disposable.md) release the previous one.

## Things to know

- **Requests are counted.** The screen stays on until the last one is released. Disposing one twice does no harm, and
  `Clear()` releases them all.
- **Use it on the UI thread.** Android, iOS and WinUI need it.
- **It uses a lot of battery.** Hold a request only while someone is likely to be watching.

## What each platform does

| Platform | How the screen is kept on |
| --- | --- |
| Windows (WinUI), Android, iOS, tvOS | `DisplayRequest` |
| WebAssembly | `DisplayRequest`, in browsers with the Screen Wake Lock API. The browser drops it when the tab is hidden and it [doesn't come back](https://github.com/unoplatform/uno/issues/27616). |
| Desktop on Windows | A power request, because `DisplayRequest` [does nothing on desktop](https://github.com/unoplatform/uno/issues/26094) |
| Desktop on macOS and Linux | **Not supported.** The screen can turn off. The app logs one warning the first time it's asked. |

`DisplayRequestManager` in `AppTemplate.Core` does the counting. The platform part is `DisplayWakeLock`: one in `Services`,
and one in `Platforms/Desktop` for the desktop app.

## Checking it on Windows

Run this in an elevated terminal while a request is active. The app is listed under both `DISPLAY` and `SYSTEM`:

```powershell
powercfg /requests
```
