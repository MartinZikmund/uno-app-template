namespace MZikmund.UnoApp.WizardUi.Steps;

public sealed partial class FeaturesStep : UserControl
{
    public FeaturesStep(WizardViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public WizardViewModel ViewModel { get; }
}
