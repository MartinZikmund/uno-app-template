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
    [DataRow(Shortcut.Comma, VirtualKeyModifiers.Windows, true, "Cmd+,")]
    [DataRow(VirtualKey.Z, VirtualKeyModifiers.Menu | VirtualKeyModifiers.Shift, true, "Option+Shift+Z")]
    [DataRow(VirtualKey.Left, VirtualKeyModifiers.Menu, false, "Alt+Left")]
    public void ToString_InABrowser_HasNoSymbols(VirtualKey key, VirtualKeyModifiers modifiers, bool isApple, string expected) =>
        new Shortcut(key, modifiers).ToString(isApple, isBrowser: true).Should().Be(expected, "Uno would download a font of 16 MB for them");

    [TestMethod]
    [DataRow("MacIntel", true)]
    [DataRow("iPhone", true)]
    [DataRow("iPad", true)]
    [DataRow("Win32", false)]
    [DataRow("Linux x86_64", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void IsApplePlatform_GoesByWhatTheBrowserSays(string? platform, bool expected) =>
        Shortcut.IsApplePlatform(platform).Should().Be(expected);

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
