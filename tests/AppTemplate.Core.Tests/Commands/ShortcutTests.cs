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

        shortcut.ToString(isApple: false, isBrowser: false).Should().Be(expected);
        shortcut.ToString(isApple: true, isBrowser: false).Should().Be(expectedOnApple);
    }

    [TestMethod]
    public void GetMenuText_KeysPeopleCanFind_ReadsLikeOnTheKeyboard()
    {
        Shortcut shortcut = new(VirtualKey.F5, VirtualKeyModifiers.Shift);

        shortcut.GetMenuText(isIOS: false).Should().Be($"{shortcut}");
    }

    [TestMethod]
    public void GetMenuText_KeyThatDependsOnTheKeyboard_IsNull() =>
        Shortcut.Back(isApple: true).GetMenuText(isIOS: false).Should().BeNull("only a US keyboard types [ with it");

    [TestMethod]
    public void GetMenuText_OnIOS_IsNull() =>
        new Shortcut(VirtualKey.F5).GetMenuText(isIOS: true).Should().BeNull("Uno doesn't get the keys there");

    [TestMethod]
    public void Back_OnApple_LeavesTheKeysForMovingByAWordAlone()
    {
        Shortcut.Back(isApple: false).Should().Be(new Shortcut(VirtualKey.Left, VirtualKeyModifiers.Menu));
        Shortcut.Back(isApple: true).Should().Be(new Shortcut(Shortcut.OpenBracket, VirtualKeyModifiers.Windows));
    }
}
