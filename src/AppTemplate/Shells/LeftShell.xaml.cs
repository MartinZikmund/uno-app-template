using AppTemplate.Core.ViewModels;

namespace AppTemplate.Shells;

/// <summary>
/// A pane with the sections on the left, or a bottom bar on phones.
/// </summary>
public sealed partial class LeftShell : UserControl, IShell
{
    public LeftShell(SectionsViewModel sections, WindowShellViewModel window)
    {
        InitializeComponent();
        PageHost.Initialize(window);
        NavView.ShowSections(sections);
        BottomBar.Initialize(sections);
    }

    public Frame RootFrame => PageHost.Frame;
}
