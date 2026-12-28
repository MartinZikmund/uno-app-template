namespace MZikmund.UnoApp.WizardUi.Steps;

public sealed partial class ShellStep : UserControl
{
    public ShellStep(WizardViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public WizardViewModel ViewModel { get; }
}
