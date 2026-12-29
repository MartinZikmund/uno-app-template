using AppTemplate.Core.ViewModels;

namespace AppTemplate.Shells;

/// <summary>
/// The sections in a row above the page, or a bottom bar on phones.
/// </summary>
public sealed partial class TopShell : UserControl, IShell
{
    public TopShell(SectionsViewModel sections, WindowShellViewModel window)
    {
        InitializeComponent();
        PageHost.Initialize(window);
        NavView.ShowSections(sections, showFooterTitles: false);
        BottomBar.Initialize(sections);
    }

    public Frame RootFrame => PageHost.Frame;
}
