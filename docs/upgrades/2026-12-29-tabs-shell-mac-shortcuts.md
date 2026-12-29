---
title: Make the tabs shell's shortcuts work on a Mac
impact: recommended
features: []
platforms: [desktop, wasm]
---

## Why

On macOS, ⌘W closed the window with all its tabs instead of one tab, even while a dialog was open. Uno's own menu has that
shortcut, and macOS asks the menu first.

⌘T and ⌘1 to ⌘9 did nothing while somebody typed in a text box, because
[Uno ignores accelerators with ⌘ there](https://github.com/unoplatform/uno/issues/28124). In a browser on a Mac or an iPad, the
app listened for Ctrl instead of ⌘.

Now they work, and ⇧⌘W closes the window, as in other Mac apps with tabs. Only in a browser, some keys still belong to the
browser, which `docs/document-tabs.md` lists.

If somebody installed your app from a browser, ⌘W or Ctrl+W closed it with all its tabs while a dialog was open. Now it does
nothing then. Nothing else changes on Windows, on Linux and in a browser on a PC.

## Who is affected

Only apps with the tabs shell, which have `src/AppTemplate/Shells/TabsShell.xaml.cs`. Skip this if you've just added the shell
from a version of the template that has `src/AppTemplate.Core/Infrastructure/Keyboard.cs` with a `GetKey` method.

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell tabs -o ../fresh-app
   ```

   Copy these into your app, then delete it:

   - `src/AppTemplate.Core/Infrastructure/Keyboard.cs`
   - `src/AppTemplate/Shells/TabsShell.Mac.cs`, if your app runs on desktop
   - `tests/AppTemplate.Core.Tests/Infrastructure/KeyboardTests.cs`
   - `docs/document-tabs.md`

2. In `src/AppTemplate/Shells/TabsShell.xaml.cs`, add `using AppTemplate.Core.Infrastructure;` and this field:

   ```csharp
   // Those with ⌘. All others are accelerators.
   private readonly Dictionary<VirtualKey, Action> _commandShortcuts = [];
   ```

3. In `AddShortcuts` in the same file, replace this line:

   ```csharp
   var command = OperatingSystem.IsMacOS() ? VirtualKeyModifiers.Windows : VirtualKeyModifiers.Control;
   ```

   with:

   ```csharp
   #if HAS_UNO
           if (Keyboard.IsApple)
           {
               LeaveCommandWToTabs();
               Loaded += (_, _) => ListenForCommandKey();
           }
   #endif
   ```

   Further down, in its local function `AddShortcut`, replace this line:

   ```csharp
   KeyboardAccelerator shortcut = new() { Modifiers = command, Key = key };
   ```

   with:

   ```csharp
   // Uno ignores accelerators with ⌘ in a text box: https://github.com/unoplatform/uno/issues/28124
   if (Keyboard.IsApple)
   {
       _commandShortcuts.Add(key, action);
       return;
   }

   KeyboardAccelerator shortcut = new() { Modifiers = VirtualKeyModifiers.Control, Key = key };
   ```

   And in the `Invoked` handler below it, replace these lines:

   ```csharp
   args.Handled = !IsDialogOpen();
   if (args.Handled)
   {
       action();
   }
   ```

   with:

   ```csharp
   args.Handled = true;
   Run(action);
   ```

4. Below `AddShortcuts`, add:

   ```csharp
   // Only the desktop has menus.
   static partial void LeaveCommandWToTabs();

   #if HAS_UNO
   // On the topmost element, because Uno sends keys there when nothing has the focus:
   // https://github.com/unoplatform/uno/issues/25004
   private void ListenForCommandKey()
   {
       UIElement top = this;
       while (VisualTreeHelper.GetParent(top) is UIElement parent)
       {
           top = parent;
       }

       top.PreviewKeyDown -= Top_PreviewKeyDown;
       top.PreviewKeyDown += Top_PreviewKeyDown;
   }

   // Not KeyDown, because a text box goes by the key's place: on a French keyboard, it would undo with ⌘W.
   private void Top_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
   {
       if (!e.Handled && Keyboard.GetModifiers(e) == VirtualKeyModifiers.Windows
           && _commandShortcuts.TryGetValue(Keyboard.GetKey(e), out var action))
       {
           e.Handled = true;
           Run(action);
       }
   }
   #endif

   // Shortcuts do nothing while a dialog is open, but still count as handled. Otherwise, a browser would take Ctrl+W or ⌘W
   // and close an installed app.
   private void Run(Action action)
   {
       if (!IsDialogOpen())
       {
           action();
       }
   }
   ```

   Shortcuts of your own that you add with `AddShortcut` work the same way. If you've written them as accelerators with
   `VirtualKeyModifiers.Windows`, add them with `AddShortcut` too.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then run the app on a Mac, open three tabs, and click into a text box. ⌘1 opens the first tab, ⌘T a new one, and ⌘W closes only
that one. In the File menu, Close Window has ⇧⌘W. While a dialog is open, ⌘W does nothing.
