using System.Runtime.CompilerServices;
using AppTemplate.Core.Infrastructure;
using AwesomeAssertions;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AppTemplate.Core.Tests.Infrastructure;

[TestClass]
public class KeyboardTests
{
    [TestMethod]
    [DataRow("MacIntel", true)]
    [DataRow("iPhone", true)]
    [DataRow("iPad", true)]
    [DataRow("Win32", false)]
    [DataRow("Linux x86_64", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void IsApplePlatform_GoesByWhatTheBrowserSays(string? platform, bool expected) =>
        Keyboard.IsApplePlatform(platform).Should().Be(expected);

    // It has no public constructor.
    [TestMethod]
    public void GetModifiers_KeyEvent_FindsThemInUno() =>
        Keyboard.GetModifiers((KeyRoutedEventArgs)RuntimeHelpers.GetUninitializedObject(typeof(KeyRoutedEventArgs)))
            .Should().Be(VirtualKeyModifiers.None, "it throws if an update of Uno renames the property, see docs/menu-commands.md");
}
