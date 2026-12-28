using System.ComponentModel;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;
using MZikmund.UnoApp.WizardUi.Models;
using MZikmund.UnoApp.WizardUi.Steps;

namespace MZikmund.UnoApp.WizardUi;

public sealed partial class MainPage : Page
{
    private readonly Dictionary<StepKind, UIElement> _steps = [];

    public MainPage(WizardViewModel viewModel)
    {
        ViewModel = viewModel;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        InitializeComponent();
        Loaded += async (_, _) => await ViewModel.LoadAsync();
    }

    public WizardViewModel ViewModel { get; }

    public static string TitleOf(StepItem? step) => step?.Title ?? "";

    public static string StepName(string position, StepItem? step) => $"{position}, {TitleOf(step)}";

    public static string NameOrPlaceholder(string name) => name.Trim() is { Length: > 0 } trimmed ? trimmed : "Your app";

    public static string VersionText(string version) => version.Length > 0 ? $"Template {version}" : "";

    public static string CreateText(bool isBusy) => isBusy ? "Creating" : "Create app";

    public static Visibility ShowCreate(bool isFinishStep, bool canCreate) => View.Show(isFinishStep && canCreate);

    public static Visibility ShowShell(ShellItem? shell) => View.Show(shell is not null);

    public static string ShellId(ShellItem? shell) => shell?.Id ?? "";

    public static string ShellName(ShellItem? shell) => shell?.Name ?? "";

    private async void OnRetryClick(object sender, RoutedEventArgs e) => await ViewModel.LoadAsync();

    private void OnStepSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is StepItem step)
        {
            ViewModel.SelectedStep = step;
        }
    }

    private void OnStepMenuOpening(object? sender, object e)
    {
        StepMenu.Items.Clear();
        foreach (var step in ViewModel.Steps)
        {
            RadioMenuFlyoutItem item = new()
            {
                Text = step.Title,
                Icon = new FontIcon { Glyph = step.Glyph },
                IsChecked = step == ViewModel.SelectedStep,
                MinWidth = 240,
                MinHeight = 44,
                KeyboardAcceleratorTextOverride = step.NeedsAttention ? "Needs a fix" : "",
            };
            AutomationProperties.SetAutomationId(item, $"{step.AutomationId}_Menu");
            AutomationProperties.SetName(item, step.AutomationName);
            item.Click += (_, _) => ViewModel.SelectedStep = step;
            StepMenu.Items.Add(item);
        }
    }

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        // Somebody with a keyboard would otherwise have to go back up to what they came for.
        var byKeyboard = NextButton.FocusState == FocusState.Keyboard;
        ViewModel.NextCommand.Execute(null);
        if (byKeyboard)
        {
            DispatcherQueue.TryEnqueue(() => (FocusManager.FindFirstFocusableElement(StepHost) as Control)?.Focus(FocusState.Keyboard));
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WizardViewModel.SelectedStep) && ViewModel.SelectedStep is { } step)
        {
            ShowStep(step);
        }
    }

    private void ShowStep(StepItem step)
    {
        if (!_steps.TryGetValue(step.Kind, out var content))
        {
            content = step.Kind switch
            {
                StepKind.App => new AppStep(ViewModel),
                StepKind.Shell => new ShellStep(ViewModel),
                StepKind.Platforms => new PlatformsStep(ViewModel),
                StepKind.Features => new FeaturesStep(ViewModel),
                StepKind.Details => new DetailsStep(ViewModel),
                _ => new FinishStep(ViewModel),
            };
            _steps[step.Kind] = content;
        }

        StepHost.Content = content;
        StepScroller.ChangeView(null, 0, null, disableAnimation: true);
        if (!ReferenceEquals(Navigation.SelectedItem, step))
        {
            Navigation.SelectedItem = step;
        }

        FrameworkElementAutomationPeer.FromElement(StepTitle)?.RaiseNotificationEvent(
            AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, StepName(ViewModel.StepPosition, step), "Step");
    }
}
