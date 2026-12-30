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
        Loaded += (_, _) => ViewModel.LoadCommand.Execute(null);
    }

    public WizardViewModel ViewModel { get; }

    public static string TitleOf(StepItem? step) => step?.Title ?? "";

    public static string StepName(string position, StepItem? step) => $"{position}, {TitleOf(step)}";

    public static string NameOrPlaceholder(string name) => name.Trim() is { Length: > 0 } trimmed ? trimmed : "Your app";

    /// <summary>A phone only has room for the number.</summary>
    public static string VersionText(string version, NavigationViewPaneDisplayMode pane) =>
        version.Length > 0 && pane != NavigationViewPaneDisplayMode.LeftMinimal ? $"Template {version}" : version;

    public static string CreateText(bool isBusy) => isBusy ? "Creating" : "Create app";

    public static Visibility ShowCreate(bool isFinishStep, bool canCreate) => View.Show(isFinishStep && canCreate);

    public static Visibility ShowShell(ShellItem? shell) => View.Show(shell is not null);

    public static string ShellId(ShellItem? shell) => shell?.Id ?? "";

    public static string ShellName(ShellItem? shell) => shell?.Name ?? "";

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

        // In the list of steps the focus stays, so arrow keys go on from there.
        var isFromList = ReferenceEquals(Navigation.SelectedItem, step);
        var focus = isFromList ? null : FocusForNewStep();
        StepHost.Content = content;
        StepScroller.ChangeView(null, 0, null, disableAnimation: true);
        if (!isFromList)
        {
            Navigation.SelectedItem = step;
        }

        if (focus is { } state)
        {
            // The step can't take the focus before it has loaded.
            DispatcherQueue.TryEnqueue(() => FocusStep(state));
        }

        FrameworkElementAutomationPeer.FromElement(StepTitle)?.RaiseNotificationEvent(
            AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, StepName(ViewModel.StepPosition, step), "Step");
    }

    private void FocusStep(FocusState state)
    {
        StepHost.UpdateLayout();
        var target = ViewModel.RequestedField is { } requested ? Find(StepHost, requested) : null;
        if (target is null && state == FocusState.Keyboard)
        {
            target = FocusManager.FindFirstFocusableElement(StepHost) as Control;
        }

        if (target is null)
        {
            // Nobody sees where a click puts the focus, so it goes where a space changes nothing.
            // From there, arrow keys scroll and Tab goes on in the step.
            StepScroller.IsTabStop = true;
            target = StepScroller;
        }

        target.Focus(state);
    }

    // Otherwise, Tab would stop at it on the way to every step.
    private void OnStepScrollerLostFocus(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource == StepScroller)
        {
            StepScroller.IsTabStop = false;
        }
    }

    /// <summary>How to focus the new step, or <see langword="null"/> to leave the focus where it is.</summary>
    private FocusState? FocusForNewStep()
    {
        var focused = XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as Control : null;

        // Enter in a text box counts as well, however the focus got there.
        var state = focused is TextBox or { FocusState: FocusState.Keyboard } ? FocusState.Keyboard : FocusState.Pointer;
        if (IsInStep(focused))
        {
            return state;
        }

        // After a click it stays on the button as long as that's there. In the step, a space would switch something,
        // and a phone would open its keyboard.
        var isLeaving = (focused == NextButton && !ViewModel.CanGoNext) || (focused == BackButton && !ViewModel.CanGoBack);
        return (focused == NextButton || focused == BackButton) && (state == FocusState.Keyboard || isLeaving) ? state : null;
    }

    private bool IsInStep(DependencyObject? element)
    {
        while (element is not null && element != StepHost)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        return element is not null;
    }

    private static Control? Find(DependencyObject parent, string automationId)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            var found = child is Control { Visibility: Visibility.Visible } control && AutomationProperties.GetAutomationId(control) == automationId
                ? control
                : Find(child, automationId);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}
