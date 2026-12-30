using Windows.System;

namespace AppTemplate.Core.Infrastructure;

/// <summary>
/// Whether people last used a finger or a mouse, or the keys of a keyboard, a gamepad or a remote.
/// </summary>
public sealed class LastInput
{
    public bool IsPointer { get; private set; }

    public void OnPointer() => IsPointer = true;

    public void OnKey(VirtualKey key, bool isInTextBox)
    {
        // Android sends its Back button as a key, on a phone too, and an on-screen keyboard sends some keys to the text box.
        if (key != VirtualKey.GoBack && !isInTextBox)
        {
            IsPointer = false;
        }
    }
}
