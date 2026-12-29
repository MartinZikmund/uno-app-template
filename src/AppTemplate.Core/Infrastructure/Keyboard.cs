using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AppTemplate.Core.Infrastructure;

/// <summary>
/// What a shell needs to know when it listens for shortcuts itself.
/// </summary>
public static class Keyboard
{
    /// <summary>Whether it has ⌘ in place of Ctrl. In a browser, only the browser knows.</summary>
    public static bool IsApple { get; } = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() ||
        (OperatingSystem.IsBrowser() && IsApplePlatform(JSHost.GlobalThis.GetPropertyAsJSObject("navigator")?.GetPropertyAsString("platform")));

    /// <summary>Whether this is what a browser calls a Mac, an iPhone or an iPad.</summary>
    public static bool IsApplePlatform(string? platform) =>
        platform is not null && (platform.StartsWith("Mac", StringComparison.Ordinal) || platform.StartsWith("iP", StringComparison.Ordinal));

#if HAS_UNO
    // Internal in Uno, but the public InputKeyboardSource is wrong on macOS: it forgets ⌘ when ⇧, ⌥ or ⌃ goes up or down,
    // and doesn't know the ⌘ on the right. This can go once https://github.com/unoplatform/uno/issues/28126 is fixed.
    /// <summary>The modifiers that were held when somebody pressed the key of this event.</summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_KeyboardModifiers")]
    public static extern VirtualKeyModifiers GetModifiers(KeyRoutedEventArgs e);
#endif
}
