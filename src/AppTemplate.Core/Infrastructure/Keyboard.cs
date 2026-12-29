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

    // On macOS and in browsers, Uno goes by a key's place on a US keyboard, so ⌘Z on a French one would be ⌘W.
    // This can go once https://github.com/unoplatform/uno/issues/28125 is fixed.
    /// <summary>The key of this event, by the letter it types.</summary>
    public static VirtualKey GetKey(KeyRoutedEventArgs e) => GetKey(e.Key, GetCharacter(e));

    /// <summary>The key by the letter it types. Digits and letters of other alphabets go by their place.</summary>
    public static VirtualKey GetKey(VirtualKey place, char? character)
    {
        var isLetter = place is >= VirtualKey.A and <= VirtualKey.Z;

        // VK_OEM_1 to VK_OEM_102, the signs. Keys that type nothing, such as ⌘ itself, can come with a random character on
        // macOS: https://github.com/unoplatform/uno/issues/26944
        var isSign = (int)place is >= 0xBA and <= 0xE2;

        return character switch
        {
            { } letter when char.IsAsciiLetter(letter) && (isLetter || isSign) => (VirtualKey)char.ToUpperInvariant(letter),
            { } sign when char.IsAscii(sign) && isLetter => VirtualKey.None,
            _ => place,
        };
    }

    // Internal in Uno too.
    /// <summary>What the key of this event types, if anything.</summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_UnicodeKey")]
    public static extern char? GetCharacter(KeyRoutedEventArgs e);
#endif
}
