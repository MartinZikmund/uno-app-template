using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using MZikmund.UnoApp.WizardUi.Models;
using Windows.Foundation;

namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>
/// Small pictures of what somebody picked, in as many rows as they need. They're the ones from the steps, so people
/// recognize them, and a tooltip has the name. For the keyboard and screen readers they aren't there, since the text next
/// to them and the steps say the same.
/// </summary>
public sealed partial class PictureStrip : Panel
{
    public static readonly DependencyProperty PicturesProperty = DependencyProperty.Register(
        nameof(Pictures), typeof(IReadOnlyList<Picture>), typeof(PictureStrip), new PropertyMetadata(null, OnChanged));

    private const double _spacing = 8;

    public IReadOnlyList<Picture>? Pictures
    {
        get => (IReadOnlyList<Picture>?)GetValue(PicturesProperty);
        set => SetValue(PicturesProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(availableSize);
        }

        return Place(availableSize.Width, null);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(finalSize.Width, (child, bounds) => child.Arrange(bounds));
        return finalSize;
    }

    private Size Place(double width, Action<UIElement, Rect>? arrange)
    {
        double left = 0, top = 0, rowHeight = 0, widest = 0;
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            if (left > 0 && left + size.Width > width)
            {
                left = 0;
                top += rowHeight + _spacing;
                rowHeight = 0;
            }

            arrange?.Invoke(child, new(left, top, size.Width, size.Height));
            widest = Math.Max(widest, left + size.Width);
            rowHeight = Math.Max(rowHeight, size.Height);
            left += size.Width + _spacing;
        }

        return new(widest, top + rowHeight);
    }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        // The choices are looked at again with every change, and most of the time these are still the same.
        if (args is not { OldValue: IReadOnlyList<Picture> before, NewValue: IReadOnlyList<Picture> after } || !before.SequenceEqual(after))
        {
            ((PictureStrip)sender).ShowPictures();
        }
    }

    private void ShowPictures()
    {
        Children.Clear();
        foreach (var picture in Pictures ?? [])
        {
            FrameworkElement image = picture.Platform is { } platform
                ? new Viewbox { Width = 32, Child = new PlatformDrawing { Id = platform } }
                : new FontIcon { FontSize = 16, Glyph = picture.Glyph ?? Picture.NeutralGlyph };
            AutomationProperties.SetAccessibilityView(image, AccessibilityView.Raw);

            // The background lets the pointer hit the gaps in the picture too.
            Border child = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Child = image };
            ToolTipService.SetToolTip(child, picture.Name);
            Children.Add(child);
        }
    }
}
