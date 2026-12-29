namespace MZikmund.UnoApp.WizardUi.Steps;

public sealed partial class PlatformsStep : UserControl
{
    public PlatformsStep(WizardViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public WizardViewModel ViewModel { get; }
}
