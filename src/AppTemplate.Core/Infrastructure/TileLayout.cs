using Microsoft.UI.Xaml.Input;

namespace AppTemplate.Core.Infrastructure;

/// <summary>
/// Sizes the tiles of the start page, so that they fill the window and stay easy to read and hit. See docs/tiles-shell.md.
/// </summary>
/// <param name="Columns">Tiles in a row.</param>
/// <param name="Width">Width of each tile.</param>
/// <param name="Height">Height of each tile. Large text can make a row higher.</param>
public readonly record struct TileLayout(int Columns, double Width, double Height)
{
    public const double MinimumWidth = 160;
    public const double MinimumHeight = 104;
    public const double MaximumWidth = 480;
    private const double MaximumHeight = 360;
    private const int PhoneColumns = 2;

    /// <summary>
    /// How much larger everything on the start page gets on a TV or another big screen. Half a full HD screen is the
    /// size it's made for, so there it's twice as large.
    /// </summary>
    public static double GetMagnification(double width, double height) =>
        Math.Clamp(Math.Min(width / 960, height / 540), 1, 2);

    /// <summary>
    /// Finds the number of columns with the biggest tiles. If they'd get too small, they keep the smallest size, and
    /// the page scrolls.
    /// </summary>
    public static TileLayout Fit(int count, double width, double height, double spacing, bool isPhone)
    {
        if (isPhone)
        {
            return Create(Math.Clamp(count, 1, PhoneColumns));
        }

        var best = Create(1);
        for (var columns = 2; columns <= count && Create(columns) is { Width: >= MinimumWidth } next; columns++)
        {
            // The same size with fewer rows needs less scrolling.
            var difference = Math.Min(next.Width, next.Height) - Math.Min(best.Width, best.Height);
            if (difference > 0 || (difference == 0 && GetRows(columns) < GetRows(best.Columns)))
            {
                best = next;
            }
        }

        return best;

        int GetRows(int columns) => Math.Max(1, (count + columns - 1) / columns);

        TileLayout Create(int columns)
        {
            var rows = GetRows(columns);
            var tileWidth = Math.Clamp((width - ((columns - 1) * spacing)) / columns, 0, MaximumWidth);
            var tileHeight = (height - ((rows - 1) * spacing)) / rows;

            // Higher than wide looks like a door.
            return new(columns, tileWidth, Math.Max(MinimumHeight, Math.Min(tileHeight, Math.Min(tileWidth, MaximumHeight))));
        }
    }

    /// <summary>
    /// The tile an arrow key leads to. Left and right go on in the next row, and an incomplete last row catches every way
    /// down. The same tile at the end, and <see langword="null"/> above the first row.
    /// </summary>
    public int? Move(int index, FocusNavigationDirection direction, int count) => direction switch
    {
        FocusNavigationDirection.Left => Math.Max(0, index - 1),
        FocusNavigationDirection.Right => Math.Min(count - 1, index + 1),
        FocusNavigationDirection.Up when index >= Columns => index - Columns,
        FocusNavigationDirection.Down => index / Columns < (count - 1) / Columns ? Math.Min(count - 1, index + Columns) : index,
        _ => null,
    };
}
