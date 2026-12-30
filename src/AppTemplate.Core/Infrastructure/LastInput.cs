using Windows.System;

namespace AppTemplate.Core.Infrastructure;

/// <summary>
/// Whether people last used a finger or a mouse, or the keys of a keyboard, a gamepad or a remote.
/// </summary>
/// <param name="isPointer">What to go by until people use anything. A screen reader opens things without either.</param>
public sealed class LastInput(bool isPointer = false)
{
    public bool IsPointer { get; private set; } = isPointer;

    public void OnPointer() => IsPointer = true;

    public void OnKey(VirtualKey key, bool isInTextBox)
    {
        // An on-screen keyboard sends some keys to the text box.
        if (MovesOrPresses(key) && !isInTextBox)
        {
            IsPointer = false;
        }
    }

    // Android sends a phone's buttons as keys too, such as Back and the volume.
    private static bool MovesOrPresses(VirtualKey key) => key
        is VirtualKey.Tab or VirtualKey.Enter or VirtualKey.Space or VirtualKey.Escape
        or (>= VirtualKey.PageUp and <= VirtualKey.Down)
        or (>= VirtualKey.GamepadA and <= VirtualKey.GamepadRightThumbstickLeft);
}
