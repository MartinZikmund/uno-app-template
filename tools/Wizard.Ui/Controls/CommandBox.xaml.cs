using Microsoft.UI.Xaml.Automation.Peers;
using Windows.ApplicationModel.DataTransfer;

namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>Something to run in a terminal, with a button that copies it.</summary>
public sealed partial class CommandBox : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(CommandBox), new PropertyMetadata(""));

    public static readonly DependencyProperty CopyNameProperty =
        DependencyProperty.Register(nameof(CopyName), typeof(string), typeof(CommandBox), new PropertyMetadata("Copy the command"));

    public static readonly DependencyProperty IsReadyProperty =
        DependencyProperty.Register(nameof(IsReady), typeof(bool), typeof(CommandBox), new PropertyMetadata(true));

    private readonly DispatcherTimer _copiedTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    public CommandBox()
    {
        InitializeComponent();
        _copiedTimer.Tick += (_, _) => ShowCopied(false);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>What a screen reader calls the button, when there's more than one.</summary>
    public string CopyName
    {
        get => (string)GetValue(CopyNameProperty);
        set => SetValue(CopyNameProperty, value);
    }

    public bool IsReady
    {
        get => (bool)GetValue(IsReadyProperty);
        set => SetValue(IsReadyProperty, value);
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        DataPackage package = new();
        package.SetText(Text);
        Clipboard.SetContent(package);
        ShowCopied(true);
        FrameworkElementAutomationPeer.FromElement((UIElement)sender)?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, "Copied", "Copied");
    }

    private void ShowCopied(bool copied)
    {
        _copiedTimer.Stop();
        CopyIcon.Glyph = copied ? "\uE73E" : "\uE8C8";
        CopyLabel.Text = copied ? "Copied" : "Copy";
        if (copied)
        {
            _copiedTimer.Start();
        }
    }
}
