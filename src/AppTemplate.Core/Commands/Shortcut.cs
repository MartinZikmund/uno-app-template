using Windows.System;

namespace AppTemplate.Core.Commands;

/// <summary>
/// Keys that run a command, such as Ctrl+S.
/// </summary>
public sealed record Shortcut(VirtualKey VirtualKey, VirtualKeyModifiers Modifiers = VirtualKeyModifiers.None)
{
    /// <summary><see cref="VirtualKey"/> has no name for it.</summary>
    public const VirtualKey Comma = (VirtualKey)0xBC;

    /// <summary>The key [, which has no name there either.</summary>
    public const VirtualKey OpenBracket = (VirtualKey)0xDB;

    private static readonly bool _isApple = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS();

    /// <summary>A key with Ctrl, or with ⌘ on Apple's systems.</summary>
    public static Shortcut Ctrl(VirtualKey key, VirtualKeyModifiers others = VirtualKeyModifiers.None) =>
        new(key, others | (_isApple ? VirtualKeyModifiers.Windows : VirtualKeyModifiers.Control));

    /// <summary>Goes back to the last page: Alt+Left, or ⌘+[ on Apple's systems.</summary>
    public static Shortcut Back() => Back(_isApple);

    // On Apple's systems, ⌥+Left goes back one word in a text box.
    public static Shortcut Back(bool isApple) =>
        isApple ? new(OpenBracket, VirtualKeyModifiers.Windows) : new(VirtualKey.Left, VirtualKeyModifiers.Menu);

    /// <summary>The keys as menus show them.</summary>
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
