using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;
using AppTemplate.Shells;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AppTemplate.Views;

public partial class StartViewBase : ViewBase<StartViewModel> { }

/// <summary>
/// The tiles. Its sizes in XAML are for a small window. A bigger one magnifies all of them. See docs/tiles-shell.md.
/// </summary>
[NavigationInfo(NavigationSection.Start)]
public sealed partial class StartView : StartViewBase
{
    private readonly List<SectionTile> _tiles = [];
    private readonly List<Button> _buttons = [];

    public StartView()
    {
        InitializeComponent();

        // The view model exists only from Loading on.
        Loading += (_, _) => AddSections();
        SizeChanged += (_, _) => UpdateMagnification();
    }

    private void AddSections()
    {
        if (ViewModel is null || _tiles.Count > 0)
        {
            return;
        }

        foreach (var section in ViewModel.Tiles)
        {
            SectionTile tile = new(section, _tiles.Count) { Command = ViewModel.OpenCommand, CommandParameter = section };
            _tiles.Add(tile);
            TilesPanel.Children.Add(tile);
            AutomationProperties.SetPositionInSet(tile, _tiles.Count);
            AutomationProperties.SetSizeOfSet(tile, ViewModel.Tiles.Count);
        }

        foreach (var section in ViewModel.Buttons)
        {
            Button button = new()
            {
                Command = ViewModel.OpenCommand,
                CommandParameter = section,
                Content = section.Glyph,
                Style = (Style)Resources["HeaderButtonStyle"],
            };
            AutomationProperties.SetName(button, section.Title);
            AutomationProperties.SetAutomationId(button, section.AutomationId);
            ToolTipService.SetToolTip(button, section.Title);
            _buttons.Add(button);
            ButtonsPanel.Children.Add(button);
        }

        UpdateTiles();

        // Back to where people came from
        if ((_tiles.Concat(_buttons).FirstOrDefault(button => button.CommandParameter == ViewModel.LastOpened) ?? _tiles.FirstOrDefault()) is { } start)
        {
            start.Loaded += (_, _) =>
            {
                // Android TV shows the focus only after the first key otherwise.
                start.Focus(TilesShell.IsAndroidTv ? FocusState.Keyboard : FocusState.Programmatic);
                ShowFocusedTile();
            };
        }
    }

    private void UpdateMagnification()
    {
        var magnification = TileLayout.GetMagnification(ActualWidth, ActualHeight);
        Root.Width = ActualWidth / magnification;
        Root.Height = ActualHeight / magnification;
    }

    private void Scroller_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateTiles();

    private void Widths_CurrentStateChanged(object sender, VisualStateChangedEventArgs e) => UpdateTiles();

    // Otherwise, a ScrollViewer on Windows takes the arrow keys to scroll.
    private void TilesPanel_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        FocusNavigationDirection? direction = e.Key switch
        {
            VirtualKey.Left => FocusNavigationDirection.Left,
            VirtualKey.Right => FocusNavigationDirection.Right,
            VirtualKey.Up => FocusNavigationDirection.Up,
            VirtualKey.Down => FocusNavigationDirection.Down,
            _ => null,
        };

        if (direction is { } towards)
        {
            e.Handled = FocusManager.TryMoveFocus(towards, new() { SearchRoot = this });
        }
    }

    private void TilesPanel_SizeChanged(object sender, SizeChangedEventArgs e) => ShowFocusedTile();

    // With many tiles, it may be further down after a resize or on the way back. Windows scrolls only once the layout is done.
    private void ShowFocusedTile() => DispatcherQueue.TryEnqueue(() =>
        _tiles.FirstOrDefault(tile => tile.FocusState != FocusState.Unfocused)?.StartBringIntoView(new() { AnimationDesired = false }));

    // Room for the frame around the tile that has the focus
    private void TilesPanel_BringIntoViewRequested(UIElement sender, BringIntoViewRequestedEventArgs e) =>
        e.TargetRect = new(e.TargetRect.X, e.TargetRect.Y - 8, e.TargetRect.Width, e.TargetRect.Height + 16);

    private void UpdateTiles()
    {
        var margin = TilesPanel.Margin;
        var layout = TileLayout.Fit(
            _tiles.Count,
            Scroller.ActualWidth - margin.Left - margin.Right,
            Scroller.ActualHeight - margin.Top - margin.Bottom,
            TilesPanel.ColumnSpacing,
            isPhone: Widths.CurrentState == Phone);

        // The columns share the width. With a fixed one, rounding can make them too wide together, and Windows cuts off the
        // frame of the focus.
        TilesPanel.MaxWidth = (layout.Columns * TileLayout.MaximumWidth) + ((layout.Columns - 1) * TilesPanel.ColumnSpacing);
        TilesPanel.ColumnDefinitions.Clear();
        for (var column = 0; column < layout.Columns; column++)
        {
            TilesPanel.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        }

        TilesPanel.RowDefinitions.Clear();
        for (var row = 0; row * layout.Columns < _tiles.Count; row++)
        {
            TilesPanel.RowDefinitions.Add(new() { Height = GridLength.Auto });
        }

        for (var i = 0; i < _tiles.Count; i++)
        {
            var tile = _tiles[i];
            Grid.SetColumn(tile, i % layout.Columns);
            Grid.SetRow(tile, i / layout.Columns);
            tile.MinHeight = layout.Height;

            // Arrow keys, gamepads and remotes follow these. The framework swaps Left and Right in right-to-left languages.
            tile.SetValue(XYFocusLeftProperty, Find(FocusNavigationDirection.Left));
            tile.SetValue(XYFocusRightProperty, Find(FocusNavigationDirection.Right));
            tile.SetValue(XYFocusDownProperty, Find(FocusNavigationDirection.Down));
            tile.SetValue(XYFocusUpProperty, Find(FocusNavigationDirection.Up) ?? _buttons.FirstOrDefault());

            DependencyObject? Find(FocusNavigationDirection direction) =>
                layout.Move(i, direction, _tiles.Count) is { } index ? _tiles[index] : null;
        }
    }
}
