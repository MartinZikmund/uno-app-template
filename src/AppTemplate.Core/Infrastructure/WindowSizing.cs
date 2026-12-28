using Windows.Graphics;

namespace AppTemplate.Core.Infrastructure;

/// <summary>
/// Works out the size of a desktop window. The constants are in device-independent pixels. Positions, sizes and work
/// areas are in the screen's own pixels, as <c>AppWindow</c> uses them.
/// </summary>
public static class WindowSizing
{
    public const int DefaultWidth = 1180;
    public const int DefaultHeight = 800;

    /// <summary>Narrow enough for the phone layout.</summary>
    public const int MinimumWidth = 390;
    public const int MinimumHeight = 500;

    /// <summary>
    /// The default size where the system put the window, moved and shrunk only as far as it takes to fit the work area.
    /// </summary>
    public static RectInt32 GetDefaultBounds(PointInt32 position, RectInt32 workArea, double scale)
    {
        var size = Fit(DefaultWidth, DefaultHeight, workArea, scale);

        return new()
        {
            X = Math.Clamp(position.X, workArea.X, workArea.X + workArea.Width - size.Width),
            Y = Math.Clamp(position.Y, workArea.Y, workArea.Y + workArea.Height - size.Height),
            Width = size.Width,
            Height = size.Height,
        };
    }

    /// <param name="workArea">Null if the system doesn't tell. A minimum larger than the screen would leave part of the
    /// window out of reach.</param>
    public static SizeInt32 GetMinimumSize(RectInt32? workArea, double scale)
        => Fit(MinimumWidth, MinimumHeight, workArea, scale);

    private static SizeInt32 Fit(int width, int height, RectInt32? workArea, double scale) => new()
    {
        Width = Math.Min((int)Math.Round(width * scale), workArea?.Width ?? int.MaxValue),
        Height = Math.Min((int)Math.Round(height * scale), workArea?.Height ?? int.MaxValue),
    };
}
