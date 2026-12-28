using System.ComponentModel;

namespace MZikmund.UnoApp.WizardUi.Steps;

public sealed partial class FinishStep : UserControl
{
    public FinishStep(WizardViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public WizardViewModel ViewModel { get; }

    public static string Intro(bool isPreview) => isPreview
        ? "Check what you picked. Then run two commands in a terminal on your computer, and the app is there."
        : "Check what you picked, then create the app.";

    public static string CommandTitle(bool isPreview) => isPreview ? "2. Create the app" : "Or run it yourself";

    // The result is at the top, and the button that asked for it is below the page.
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if ((e.PropertyName == nameof(WizardViewModel.IsCreated) && ViewModel.IsCreated)
            || (e.PropertyName == nameof(WizardViewModel.CreateError) && ViewModel.CreateError is not null))
        {
            DispatcherQueue.TryEnqueue(() => (ViewModel.IsCreated ? SuccessBar : ErrorBar).StartBringIntoView());
        }
    }
}
