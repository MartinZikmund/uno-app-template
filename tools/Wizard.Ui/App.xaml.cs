namespace MZikmund.UnoApp.WizardUi;

public partial class App : Application
{
    private readonly Uri _server;
    private Window? _window;

    public App(Uri server)
    {
        _server = server;
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        WizardViewModel viewModel = new(new WizardApi(new HttpClient { BaseAddress = _server }));
        _window = new Window { Title = "Uno App Wizard", Content = new MainPage(viewModel) };
        _window.Activate();
    }
}
