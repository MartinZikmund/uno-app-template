using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Documents;
using MZikmund.UnoApp.WizardUi.Models;
using Windows.ApplicationModel.DataTransfer;

namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>Something to run in a terminal, with a button that copies it.</summary>
public sealed partial class CommandBox : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(CommandBox), new PropertyMetadata("", (box, _) => ((CommandBox)box).ShowText()));

    public static readonly DependencyProperty CopyNameProperty =
        DependencyProperty.Register(nameof(CopyName), typeof(string), typeof(CommandBox), new PropertyMetadata("Copy the command"));

    public static readonly DependencyProperty IsReadyProperty =
        DependencyProperty.Register(nameof(IsReady), typeof(bool), typeof(CommandBox), new PropertyMetadata(true));

    private readonly DispatcherTimer _copiedTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly TextBlock _ruler;

    public CommandBox()
    {
        InitializeComponent();
        _ruler = new() { Style = CommandText.Style, FontFamily = CommandText.FontFamily };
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

    private void OnBoxSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width != e.PreviousSize.Width)
        {
            ShowText();
        }
    }

    private void ShowText()
    {
        CommandText.Inlines.Clear();
        var available = Box.ActualWidth - Box.Padding.Left - Box.Padding.Right - Box.BorderThickness.Left - Box.BorderThickness.Right;
        if (available <= 0)
        {
            return;
        }

        var space = Measure("- -") - Measure("--");
        var lines = Text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var pieces = CommandLayout.Split(lines[i]);
            var gaps = CommandLayout.Gaps([.. pieces.Select(piece => Measure(piece.TrimEnd()))], space, available);
            for (var j = 0; j < pieces.Count; j++)
            {
                if (gaps[j] > 0)
                {
                    CommandText.Inlines.Add(new Run { Text = pieces[j][..^1] });
                    CommandText.Inlines.Add(new Run { Text = " ", CharacterSpacing = (int)(gaps[j] / CommandText.FontSize * 1000) });
                }
                else
                {
                    CommandText.Inlines.Add(new Run { Text = pieces[j] });
                }
            }

            if (i < lines.Length - 1)
            {
                CommandText.Inlines.Add(new Run { Text = "\n" });
            }
        }
    }

    private double Measure(string text)
    {
        _ruler.Text = text;
        _ruler.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        return _ruler.DesiredSize.Width;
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
