# Reduced motion

Movement on the screen makes some people dizzy, and it distracts others. They turn animations off in their system's settings.
Ask for that setting before your app slides, zooms or bounces something on its own. A short fade is usually fine.

## What happens without your help

- **Windows (WinUI)** skips page transitions, theme transitions and the `VisualTransition`s of your visual states, so put a
  state's movement there. A `Storyboard` inside a `VisualState`, one you begin yourself and composition animations still play.
- **Everywhere else**, Uno doesn't animate page transitions at all, but its controls still move, such as the pane that opens over
  the page. An app can't change that: [uno#27985](https://github.com/unoplatform/uno/issues/27985).

## Ask for the setting

`UISettings.AnimationsEnabled` looks like the answer, but outside Windows (WinUI) and Android it's always `true`:
[uno#6851](https://github.com/unoplatform/uno/issues/6851). Until that's fixed, ask each platform.

The template has no code for this. Apart from page transitions, the only movement it brings is `CardButtonStyle`, which grows by
3% under the pointer. When your app adds more, put the check in one place, such as a `ReducedMotion.IsRequested` property, with an
`#if` for each of its platforms:

| Platform | Symbol | Whether the user wants less movement |
|---|---|---|
| Windows (WinUI) | `WINDOWS` | `!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled` |
| Android | `__ANDROID__` | The same |
| iOS, tvOS | `__IOS__`, `__TVOS__` | `UIKit.UIAccessibility.IsReduceMotionEnabled` |
| WebAssembly | `__WASM__` | `Uno.Foundation.WebAssemblyRuntime.InvokeJS("matchMedia('(prefers-reduced-motion: reduce)').matches") == "true"` |
| Desktop | `__DESKTOP__` | `DesktopReducedMotion.IsRequested`, the class below |

The desktop app has to ask Windows or macOS directly. This goes into `Platforms/Desktop/DesktopReducedMotion.cs`:

```csharp
using System.Runtime.InteropServices;

namespace AppTemplate.Infrastructure;

internal static class DesktopReducedMotion
{
    private const uint GetClientAreaAnimation = 0x1042;
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    public static bool IsRequested
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                return SystemParametersInfo(GetClientAreaAnimation, 0, out var animates, 0) && !animates;
            }

            if (OperatingSystem.IsMacOS())
            {
                var workspace = Send(objc_getClass("NSWorkspace"), sel_registerName("sharedWorkspace"));
                return SendBool(workspace, sel_registerName("accessibilityDisplayShouldReduceMotion"));
            }

            return false;
        }
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint parameter, out bool value, uint update);

    [DllImport(ObjC)]
    private static extern nint objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjC)]
    private static extern nint sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern nint Send(nint receiver, nint selector);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool SendBool(nint receiver, nint selector);
}
```

On Linux it always says no, because there's no setting that every desktop shares. Newer ones answer through the
[settings portal](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Settings.html), over D-Bus.

## Use it

Don't begin the storyboard. Stop any other one that animates the same properties, because it may still be running or holding its
last value. Then set the values that yours ends with, and call the method that its `Completed` event calls:

```csharp
private void ShowCard()
{
    if (ReducedMotion.IsRequested)
    {
        HideCardStoryboard.Stop(); // Does nothing if it never began
        Card.Opacity = 1;
        OnCardShown();
        return;
    }

    ShowCardStoryboard.Begin(); // Completed calls OnCardShown
}
```

`Card` and its storyboards are only examples. Ask each time instead of keeping the answer, so the app follows a change without a
restart.

- **A storyboard that repeats** needs nothing more. For one that never ends, set the values it should rest at.
- **With `AutoReverse`**, the end is where it began, not the `To` value. Uno
  [ignores `AutoReverse`](https://github.com/unoplatform/uno/issues/10629), so there the animation itself stops at `To`.
- **`Begin()` and then `SkipToFill()`** looks shorter, but on Uno 7.0.65 it skips only the first round of a storyboard or a
  key-frame animation that repeats. And `Completed` never comes if the storyboard has an `ObjectAnimationUsingKeyFrames`.

## Try it

In Chrome or Edge, open the developer tools, then **More tools > Rendering**, and set **Emulate CSS media feature
prefers-reduced-motion** to `reduce`. It affects only that tab. For the other platforms, change the system's own setting:

| Platform | Setting |
|---|---|
| Windows | **Accessibility > Visual effects > Animation effects** |
| Android | **Remove animations**, under **Accessibility** |
| iOS | **Accessibility > Motion > Reduce Motion** |
| macOS | **Reduce motion**, under **Accessibility** |
