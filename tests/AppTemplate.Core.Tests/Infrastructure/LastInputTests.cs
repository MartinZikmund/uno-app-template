using AppTemplate.Core.Infrastructure;
using AwesomeAssertions;
using Windows.System;

namespace AppTemplate.Core.Tests.Infrastructure;

[TestClass]
public class LastInputTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void IsPointer_AtTheStart_IsWhatTheDeviceSuggests(bool isPointer) =>
        new LastInput(isPointer).IsPointer.Should().Be(isPointer);

    [TestMethod]
    [DataRow(VirtualKey.Enter)]
    [DataRow(VirtualKey.Space)]
    [DataRow(VirtualKey.Tab)]
    [DataRow(VirtualKey.Escape)]
    [DataRow(VirtualKey.Left)]
    [DataRow(VirtualKey.Up)]
    [DataRow(VirtualKey.Right)]
    [DataRow(VirtualKey.Down)]
    [DataRow(VirtualKey.Home)]
    [DataRow(VirtualKey.PageDown)]
    [DataRow(VirtualKey.GamepadA)]
    [DataRow(VirtualKey.GamepadB)]
    [DataRow(VirtualKey.GamepadDPadDown)]
    [DataRow(VirtualKey.GamepadLeftThumbstickUp)]
    public void OnKey_AfterAPointer_CountsAsKeys(VirtualKey key)
    {
        LastInput input = new(isPointer: true);

        input.OnKey(key, isInTextBox: false);

        input.IsPointer.Should().BeFalse();
    }

    // Volume and media keys have no names here. These are the numbers that Uno sends on Android.
    [TestMethod]
    [DataRow(VirtualKey.GoBack)]
    [DataRow((VirtualKey)174, DisplayName = "Volume down")]
    [DataRow((VirtualKey)175, DisplayName = "Volume up")]
    [DataRow((VirtualKey)179, DisplayName = "Play")]
    [DataRow(VirtualKey.None)]
    [DataRow(VirtualKey.Shift)]
    [DataRow(VirtualKey.Control)]
    [DataRow(VirtualKey.F1)]
    public void OnKey_ThatNeitherMovesNorPresses_KeepsWhatPeopleUsedBefore(VirtualKey key)
    {
        LastInput pointer = new(isPointer: true);
        LastInput keys = new(isPointer: false);

        pointer.OnKey(key, isInTextBox: false);
        keys.OnKey(key, isInTextBox: false);

        pointer.IsPointer.Should().BeTrue();
        keys.IsPointer.Should().BeFalse();
    }

    [TestMethod]
    [DataRow(VirtualKey.Enter)]
    [DataRow(VirtualKey.A)]
    public void OnKey_FromAnOnScreenKeyboard_StaysAPointer(VirtualKey key)
    {
        LastInput input = new(isPointer: true);

        input.OnKey(key, isInTextBox: true);

        input.IsPointer.Should().BeTrue();
    }

    [TestMethod]
    public void OnPointer_AfterKeys_CountsAsAPointer()
    {
        LastInput input = new(isPointer: false);

        input.OnPointer();

        input.IsPointer.Should().BeTrue();
    }
}
