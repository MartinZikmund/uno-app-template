using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AppTemplate.Core.Commands;

/// <summary>
/// Keys that run a command, such as Ctrl+S.
/// </summary>
public sealed record Shortcut(VirtualKey VirtualKey, VirtualKeyModifiers Modifiers = VirtualKeyModifiers.None)
{
    /// <summary><see cref="VirtualKey"/> has no name for it.</summary>
    public const VirtualKey Comma = (VirtualKey)0xBC;

    /// <summary>The key that types [ on a US keyboard. On most others, it types something else.</summary>
    public const VirtualKey OpenBracket = (VirtualKey)0xDB;

    // In a browser, only the browser knows whether it runs on a Mac.
    private static readonly bool _isApple = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() ||
        (OperatingSystem.IsBrowser() && IsApplePlatform(JSHost.GlobalThis.GetPropertyAsJSObject("navigator")?.GetPropertyAsString("platform")));

    // Ctrl, or ⌘ on Apple's systems
    private static readonly VirtualKeyModifiers _ctrl = _isApple ? VirtualKeyModifiers.Windows : VirtualKeyModifiers.Control;

    /// <summary>Whether it's one with ⌘. A KeyboardAccelerator ignores ⌘+[, and on Uno also any with ⌘ in a text box.</summary>
    /// <remarks>https://github.com/unoplatform/uno/issues/28124</remarks>
    public bool HasCommandKey => Modifiers.HasFlag(VirtualKeyModifiers.Windows);

    /// <summary>Whether a text box cuts, copies or pastes with it.</summary>
    public bool IsForClipboard => VirtualKey switch
    {
        VirtualKey.X or VirtualKey.C or VirtualKey.V => Modifiers.HasFlag(_ctrl),
        VirtualKey.Insert => Modifiers.HasFlag(_ctrl) || Modifiers.HasFlag(VirtualKeyModifiers.Shift),
        VirtualKey.Delete => Modifiers == VirtualKeyModifiers.Shift,
        _ => false,
    };

    /// <summary>Whether this is what a browser calls a Mac, an iPhone or an iPad.</summary>
    public static bool IsApplePlatform(string? platform) =>
        platform is not null && (platform.StartsWith("Mac", StringComparison.Ordinal) || platform.StartsWith("iP", StringComparison.Ordinal));

    /// <summary>A key with Ctrl, or with ⌘ on Apple's systems.</summary>
    public static Shortcut Ctrl(VirtualKey key, VirtualKeyModifiers others = VirtualKeyModifiers.None) =>
        new(key, others | _ctrl);

    /// <summary>Goes back to the last page: Alt+Left, or ⌘+[ on Apple's systems.</summary>
    public static Shortcut Back() => Back(_isApple);

    // On Apple's systems, ⌥+Left goes back one word in a text box.
    public static Shortcut Back(bool isApple) =>
        isApple ? new(OpenBracket, VirtualKeyModifiers.Windows) : new(VirtualKey.Left, VirtualKeyModifiers.Menu);

#if HAS_UNO
    /// <summary>The keys that somebody has just pressed.</summary>
    public static Shortcut From(KeyRoutedEventArgs e) => new(e.Key, GetModifiers(e));

    // Internal in Uno, but the public InputKeyboardSource is wrong on macOS: it forgets ⌘ when ⇧, ⌥ or ⌃ goes up or down,
    // and doesn't know the ⌘ on the right. See https://github.com/unoplatform/uno/issues/28126
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_KeyboardModifiers")]
    private static extern VirtualKeyModifiers GetModifiers(KeyRoutedEventArgs e);
#endif

    /// <summary>What a menu shows, or null if people couldn't run the command with these keys.</summary>
    public string? GetMenuText() => GetMenuText(OperatingSystem.IsIOS());

    // On iOS, Uno doesn't pass on the keys of a hardware keyboard: https://github.com/unoplatform/uno/issues/24751
    public string? GetMenuText(bool isIOS) => isIOS || VirtualKey == OpenBracket ? null : ToString();

    /// <summary>The keys as people write them.</summary>
    public override string ToString() => ToString(_isApple, OperatingSystem.IsBrowser());

    // Words in a browser: Uno would download a font of 16 MB for ⌘ or ←, see https://github.com/unoplatform/uno/issues/27724
    public string ToString(bool isApple, bool isBrowser)
    {
        var hasSymbols = isApple && !isBrowser;
        List<string> keys = [];
        Add(VirtualKeyModifiers.Control, hasSymbols ? "⌃" : "Ctrl");
        Add(VirtualKeyModifiers.Menu, hasSymbols ? "⌥" : isApple ? "Option" : "Alt");
        Add(VirtualKeyModifiers.Shift, hasSymbols ? "⇧" : "Shift");
        Add(VirtualKeyModifiers.Windows, hasSymbols ? "⌘" : isApple ? "Cmd" : "Win");
        keys.Add(VirtualKey switch
        {
            Comma => ",",
            OpenBracket => "[",
            VirtualKey.Left when !isBrowser => "←",
            VirtualKey.Right when !isBrowser => "→",
            VirtualKey.Up when !isBrowser => "↑",
            VirtualKey.Down when !isBrowser => "↓",
            >= VirtualKey.Number0 and <= VirtualKey.Number9 => $"{VirtualKey - VirtualKey.Number0}",
            _ => $"{VirtualKey}",
        });
        return string.Join(hasSymbols ? "" : "+", keys);

        void Add(VirtualKeyModifiers modifier, string name)
        {
            if (Modifiers.HasFlag(modifier))
            {
                keys.Add(name);
            }
        }
    }
}
