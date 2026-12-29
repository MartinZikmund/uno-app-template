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

    [TestMethod]
    [DataRow(VirtualKey.W, 'w', VirtualKey.W, DisplayName = "US keyboard")]
    [DataRow(VirtualKey.W, 'W', VirtualKey.W, DisplayName = "Caps Lock")]
    [DataRow(VirtualKey.W, 'z', VirtualKey.Z, DisplayName = "Z on a French keyboard, for Undo")]
    [DataRow(VirtualKey.Z, 'w', VirtualKey.W, DisplayName = "W on a French keyboard")]
    [DataRow(VirtualKey.Number1, '&', VirtualKey.Number1, DisplayName = "1 on a French keyboard")]
    [DataRow(VirtualKey.W, ',', VirtualKey.None, DisplayName = "The comma on a Dvorak keyboard")]
    [DataRow((VirtualKey)188, 'w', VirtualKey.W, DisplayName = "W on a Dvorak keyboard")]
    [DataRow((VirtualKey)188, ',', (VirtualKey)188, DisplayName = "The comma on a US keyboard")]
    [DataRow(VirtualKey.W, 'ц', VirtualKey.W, DisplayName = "Russian keyboard")]
    [DataRow(VirtualKey.W, 'š', VirtualKey.W, DisplayName = "Northern Sami keyboard, which has no W")]
    [DataRow(VirtualKey.F5, null, VirtualKey.F5, DisplayName = "A key that types nothing")]
    [DataRow(VirtualKey.LeftWindows, 'w', VirtualKey.LeftWindows, DisplayName = "⌘ alone, with a random character")]
    [DataRow(VirtualKey.None, 't', VirtualKey.None, DisplayName = "The right ⌘ alone, with a random character")]
    public void GetKey_GoesByTheLetter(VirtualKey place, char? character, VirtualKey expected) =>
        Keyboard.GetKey(place, character).Should().Be(expected);

    // It has no public constructor.
    [TestMethod]
    public void GetModifiersAndCharacter_KeyEvent_FindsThemInUno()
    {
        var e = (KeyRoutedEventArgs)RuntimeHelpers.GetUninitializedObject(typeof(KeyRoutedEventArgs));

        Keyboard.GetModifiers(e).Should().Be(VirtualKeyModifiers.None, "it throws if an update of Uno renames the property, see Keyboard.cs");
        Keyboard.GetCharacter(e).Should().BeNull("it throws if an update of Uno renames the property, see Keyboard.cs");
    }
}
