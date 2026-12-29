namespace MZikmund.UnoApp.WizardUi.Steps;

public sealed partial class DetailsStep : UserControl
{
    public DetailsStep(WizardViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public WizardViewModel ViewModel { get; }
}
