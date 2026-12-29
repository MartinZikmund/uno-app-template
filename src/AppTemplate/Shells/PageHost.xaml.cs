using System.Diagnostics.CodeAnalysis;
using AppTemplate.Core.ViewModels;
using AppTemplate.Infrastructure;

namespace AppTemplate.Shells;

/// <summary>
/// The open page. On heads without a title bar, it also has the row with Back and the Dev badge.
/// </summary>
public sealed partial class PageHost : UserControl
{
    public PageHost() => InitializeComponent();

    public WindowShellViewModel? ViewModel { get; private set; }

    public Frame Frame => PageFrame;

    /// <summary>Call it in the shell's constructor.</summary>
    [MemberNotNull(nameof(ViewModel))]
    public void Initialize(WindowShellViewModel viewModel) => ViewModel = viewModel;

    private Visibility GetRowVisibility(bool canGoBack)
        => !WindowShell.HasTitleBar && (canGoBack || AppEnvironment.IsDevChannel) ? Visibility.Visible : Visibility.Collapsed;
}
