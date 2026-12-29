using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MZikmund.UnoApp.WizardUi.Steps;

public sealed partial class AppStep : UserControl
{
    public AppStep(WizardViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public WizardViewModel ViewModel { get; }

    private void OnNameKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && ViewModel.NextCommand.CanExecute(null))
        {
            e.Handled = true;
            ViewModel.NextCommand.Execute(null);
        }
    }
}
