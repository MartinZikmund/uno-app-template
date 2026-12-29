using AppTemplate.Core.Commands;
using AwesomeAssertions;
using Windows.System;

namespace AppTemplate.Core.Tests.Commands;

[TestClass]
public class ShortcutTests
{
    [TestMethod]
    [DataRow(VirtualKey.S, VirtualKeyModifiers.Control, "Ctrl+S", "⌃S")]
    [DataRow(VirtualKey.S, VirtualKeyModifiers.Windows, "Win+S", "⌘S")]
    [DataRow(VirtualKey.Z, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, "Ctrl+Shift+Z", "⌃⇧Z")]
    [DataRow(VirtualKey.Left, VirtualKeyModifiers.Menu, "Alt+←", "⌥←")]
    [DataRow(VirtualKey.Number1, VirtualKeyModifiers.Control, "Ctrl+1", "⌃1")]
    [DataRow(Shortcut.Comma, VirtualKeyModifiers.Control, "Ctrl+,", "⌃,")]
    [DataRow(Shortcut.OpenBracket, VirtualKeyModifiers.Windows, "Win+[", "⌘[")]
    [DataRow(VirtualKey.F5, VirtualKeyModifiers.None, "F5", "F5")]
    public void ToString_ReadsLikeOnTheKeyboard(VirtualKey key, VirtualKeyModifiers modifiers, string expected, string expectedOnApple)
    {
        Shortcut shortcut = new(key, modifiers);

        shortcut.ToString(isApple: false).Should().Be(expected);
        shortcut.ToString(isApple: true).Should().Be(expectedOnApple);
    }

    [TestMethod]
    public void Back_OnApple_LeavesTheKeysForMovingByAWordAlone()
    {
        Shortcut.Back(isApple: false).Should().Be(new Shortcut(VirtualKey.Left, VirtualKeyModifiers.Menu));
        Shortcut.Back(isApple: true).Should().Be(new Shortcut(Shortcut.OpenBracket, VirtualKeyModifiers.Windows));
    }
}
