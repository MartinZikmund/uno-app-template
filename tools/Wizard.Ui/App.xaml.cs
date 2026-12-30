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
        // NuGet can take minutes to give up on a silent network. An error before that would be wrong, as the app still gets created.
        // WizardApi has a limit for the other calls.
        HttpClient http = new() { BaseAddress = _server, Timeout = Timeout.InfiniteTimeSpan };
        WizardViewModel viewModel = new(new WizardApi(http));
        _window = new Window { Title = "Uno App Wizard", Content = new MainPage(viewModel) };
        _window.Activate();
    }
}
