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

    private static readonly bool _isApple = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS();

    /// <summary>Whether it's one with ⌘. A KeyboardAccelerator ignores ⌘+[, and on Uno also any with ⌘ in a text box.</summary>
    public bool HasCommandKey => Modifiers.HasFlag(VirtualKeyModifiers.Windows);

    /// <summary>A key with Ctrl, or with ⌘ on Apple's systems.</summary>
    public static Shortcut Ctrl(VirtualKey key, VirtualKeyModifiers others = VirtualKeyModifiers.None) =>
        new(key, others | (_isApple ? VirtualKeyModifiers.Windows : VirtualKeyModifiers.Control));

    /// <summary>Goes back to the last page: Alt+Left, or ⌘+[ on Apple's systems.</summary>
    public static Shortcut Back() => Back(_isApple);

    // On Apple's systems, ⌥+Left goes back one word in a text box.
    public static Shortcut Back(bool isApple) =>
        isApple ? new(OpenBracket, VirtualKeyModifiers.Windows) : new(VirtualKey.Left, VirtualKeyModifiers.Menu);

    /// <summary>What a menu shows, or null if people couldn't run the command with these keys.</summary>
    public string? GetMenuText() => GetMenuText(OperatingSystem.IsIOS());

    // On iOS, Uno doesn't pass on the keys of a hardware keyboard: https://github.com/unoplatform/uno/issues/24751
    public string? GetMenuText(bool isIOS) => isIOS || VirtualKey == OpenBracket ? null : ToString();

    /// <summary>The keys as people write them.</summary>
    public override string ToString() => ToString(_isApple);

    public string ToString(bool isApple)
    {
        List<string> keys = [];
        Add(VirtualKeyModifiers.Control, "Ctrl", "⌃");
        Add(VirtualKeyModifiers.Menu, "Alt", "⌥");
        Add(VirtualKeyModifiers.Shift, "Shift", "⇧");
        Add(VirtualKeyModifiers.Windows, "Win", "⌘");
        keys.Add(VirtualKey switch
        {
            Comma => ",",
            OpenBracket => "[",
            VirtualKey.Left => "←",
            VirtualKey.Right => "→",
            VirtualKey.Up => "↑",
            VirtualKey.Down => "↓",
            >= VirtualKey.Number0 and <= VirtualKey.Number9 => $"{VirtualKey - VirtualKey.Number0}",
            _ => $"{VirtualKey}",
        });
        return string.Join(isApple ? "" : "+", keys);

        void Add(VirtualKeyModifiers modifier, string name, string appleName)
        {
            if (Modifiers.HasFlag(modifier))
            {
                keys.Add(isApple ? appleName : name);
            }
        }
    }
}
