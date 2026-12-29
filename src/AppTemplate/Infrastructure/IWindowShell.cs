using AppTemplate.Core.ViewModels;
using Microsoft.UI.Dispatching;

namespace AppTemplate.Infrastructure;

public interface IWindowShell
{
    WindowShellViewModel ViewModel { get; }

    XamlRoot? XamlRoot { get; }

    IServiceProvider ServiceProvider { get; }

    DispatcherQueue DispatcherQueue { get; }

    Frame RootFrame { get; }

    void SetTitleBar(UIElement? titleBar);

    /// <summary>
    /// Call it after something inside <see cref="Shells.IShell.TitleBarContent"/> moved, such as when a tab was added.
    /// Until then, the mouse drags the window in the control's new place instead of using it.
    /// </summary>
    void UpdateTitleBarInput();
}
