using Windows.Foundation;

namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>
/// Columns of equal width, as many as fit, with rows as tall as their tallest item. UniformGridLayout gives every item
/// the height of the first one, which cuts off longer texts.
/// </summary>
public sealed partial class EqualColumnsLayout : NonVirtualizingLayout
{
    public double MinColumnWidth { get; set; } = 240;

    public int MaxColumns { get; set; } = 4;

    public double ColumnSpacing { get; set; } = 12;

    public double RowSpacing { get; set; } = 12;

    protected override Size MeasureOverride(NonVirtualizingLayoutContext context, Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width)
            ? (MinColumnWidth * MaxColumns) + (ColumnSpacing * (MaxColumns - 1))
            : availableSize.Width;
        var columns = ColumnsIn(width);
        Size cell = new(ColumnWidth(width, columns), double.PositiveInfinity);
        foreach (var child in context.Children)
        {
            child.Measure(cell);
        }

        var heights = RowHeights(context, columns);
        return new Size(width, heights.Sum() + (RowSpacing * Math.Max(0, heights.Count - 1)));
    }

    protected override Size ArrangeOverride(NonVirtualizingLayoutContext context, Size finalSize)
    {
        var columns = ColumnsIn(finalSize.Width);
        var columnWidth = ColumnWidth(finalSize.Width, columns);
        var heights = RowHeights(context, columns);
        var top = 0.0;
        for (var i = 0; i < context.Children.Count; i++)
        {
            if (i > 0 && i % columns == 0)
            {
                top += heights[(i / columns) - 1] + RowSpacing;
            }

            context.Children[i].Arrange(new Rect(i % columns * (columnWidth + ColumnSpacing), top, columnWidth, heights[i / columns]));
        }

        return finalSize;
    }

    private int ColumnsIn(double width) =>
        Math.Clamp((int)((width + ColumnSpacing) / (MinColumnWidth + ColumnSpacing)), 1, MaxColumns);

    private double ColumnWidth(double width, int columns) => Math.Max(0, (width - (ColumnSpacing * (columns - 1))) / columns);

    private static List<double> RowHeights(NonVirtualizingLayoutContext context, int columns) =>
        [.. context.Children.Chunk(columns).Select(row => row.Max(child => child.DesiredSize.Height))];
}
