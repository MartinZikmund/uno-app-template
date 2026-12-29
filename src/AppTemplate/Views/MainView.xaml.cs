using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;

namespace AppTemplate.Views;

public partial class MainViewBase : ViewBase<MainViewModel> { }

[NavigationInfo(NavigationSection.Main)]
public sealed partial class MainView : MainViewBase
{
    public MainView()
    {
        this.InitializeComponent();
        //#if (canvasShell)

        // Makes the page fill the window. With tools or details, set it in XAML instead: docs/canvas-shell.md
        Shells.CanvasShell.SetOverlay(this, new());
        //#endif
    }
}
