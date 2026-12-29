#if __DESKTOP__
using System.Runtime.InteropServices;

namespace AppTemplate.Shells;

public sealed partial class TabsShell
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    // NSEventModifierFlagShift and NSEventModifierFlagCommand
    private const nint ShiftCommand = (1 << 17) | (1 << 20);

    // Uno's menu closes the window with ⌘W, and macOS asks the menus before the app. As in other apps with tabs, that's ⇧⌘W
    // then. Without such a menu, nothing happens: a message to nil does nothing.
    static partial void LeaveCommandWToTabs()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
        var mainMenu = Send(app, sel_registerName("mainMenu"));
        var count = Send(mainMenu, sel_registerName("numberOfItems"));
        for (nint i = 0; i < count; i++)
        {
            var menu = Send(Send(mainMenu, sel_registerName("itemAtIndex:"), i), sel_registerName("submenu"));
            var index = Send(menu, sel_registerName("indexOfItemWithTarget:andAction:"), 0, sel_registerName("performClose:"));
            if (index >= 0)
            {
                Send(Send(menu, sel_registerName("itemAtIndex:"), index), sel_registerName("setKeyEquivalentModifierMask:"), ShiftCommand);
            }
        }
    }

    [DllImport(ObjC)]
    private static extern nint objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjC)]
    private static extern nint sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern nint Send(nint receiver, nint selector);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern nint Send(nint receiver, nint selector, nint argument);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern nint Send(nint receiver, nint selector, nint first, nint second);
}
#endif
