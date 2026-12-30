using AppTemplate.Core.Infrastructure;
using AwesomeAssertions;
using Windows.System;

namespace AppTemplate.Core.Tests.Infrastructure;

[TestClass]
public class LastInputTests
{
    [TestMethod]
    public void IsPointer_AtTheStart_IsFalse() =>
        new LastInput().IsPointer.Should().BeFalse();

    [TestMethod]
    [DataRow(VirtualKey.Enter)]
    [DataRow(VirtualKey.Down)]
    [DataRow(VirtualKey.Escape)]
    [DataRow(VirtualKey.GamepadA)]
    [DataRow(VirtualKey.GamepadB)]
    public void OnKey_AfterAPointer_CountsAsKeys(VirtualKey key)
    {
        LastInput input = new();
        input.OnPointer();

        input.OnKey(key, isInTextBox: false);

        input.IsPointer.Should().BeFalse();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void OnKey_Back_KeepsWhatPeopleUsedBefore(bool isPointer)
    {
        LastInput input = new();
        if (isPointer)
        {
            input.OnPointer();
        }

        input.OnKey(VirtualKey.GoBack, isInTextBox: false);

        input.IsPointer.Should().Be(isPointer);
    }

    [TestMethod]
    [DataRow(VirtualKey.Enter)]
    [DataRow(VirtualKey.A)]
    public void OnKey_FromAnOnScreenKeyboard_StaysAPointer(VirtualKey key)
    {
        LastInput input = new();
        input.OnPointer();

        input.OnKey(key, isInTextBox: true);

        input.IsPointer.Should().BeTrue();
    }

    [TestMethod]
    public void OnPointer_AfterAKey_CountsAsAPointer()
    {
        LastInput input = new();
        input.OnKey(VirtualKey.Enter, isInTextBox: false);

        input.OnPointer();

        input.IsPointer.Should().BeTrue();
    }
}
