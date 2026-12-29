using System.Runtime.CompilerServices;
using AppTemplate.Core.Commands;
using AwesomeAssertions;
using Microsoft.UI.Xaml.Input;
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
    [DataRow(VirtualKey.X, VirtualKeyModifiers.None, true)]
    [DataRow(VirtualKey.C, VirtualKeyModifiers.None, true)]
    [DataRow(VirtualKey.V, VirtualKeyModifiers.None, true)]
    [DataRow(VirtualKey.V, VirtualKeyModifiers.Shift, true)]
    [DataRow(VirtualKey.Insert, VirtualKeyModifiers.None, true)]
    [DataRow(VirtualKey.S, VirtualKeyModifiers.None, false)]
    [DataRow(VirtualKey.Delete, VirtualKeyModifiers.None, false)]
    public void IsForClipboard_WithCtrlOrCommand_IsWhatATextBoxDoesItself(VirtualKey key, VirtualKeyModifiers others, bool expected) =>
        Shortcut.Ctrl(key, others).IsForClipboard.Should().Be(expected);

    [TestMethod]
    [DataRow(VirtualKey.Insert, VirtualKeyModifiers.Shift, true)]
    [DataRow(VirtualKey.Delete, VirtualKeyModifiers.Shift, true)]
    [DataRow(VirtualKey.Insert, VirtualKeyModifiers.None, false)]
    [DataRow(VirtualKey.C, VirtualKeyModifiers.Menu, false)]
    public void IsForClipboard_WithoutCtrlOrCommand_IsOnlyForShift(VirtualKey key, VirtualKeyModifiers modifiers, bool expected) =>
        new Shortcut(key, modifiers).IsForClipboard.Should().Be(expected);

    // It has no public constructor.
    [TestMethod]
    public void From_KeyEvent_FindsTheModifiersInUno() =>
        Shortcut.From((KeyRoutedEventArgs)RuntimeHelpers.GetUninitializedObject(typeof(KeyRoutedEventArgs)))
            .Should().Be(new Shortcut(VirtualKey.None), "it throws if an update of Uno renames them");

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
