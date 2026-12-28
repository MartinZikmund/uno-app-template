using AppTemplate.Core.Infrastructure;
using AwesomeAssertions;
using Windows.Graphics;

namespace AppTemplate.Core.Tests.Infrastructure;

// Works everything out from the constants, so the tests still pass when you change the sizes.
[TestClass]
public class WindowSizingTests
{
    private const int Width = WindowSizing.DefaultWidth;
    private const int Height = WindowSizing.DefaultHeight;
    private const int MinimumWidth = WindowSizing.MinimumWidth;
    private const int MinimumHeight = WindowSizing.MinimumHeight;

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.5)]
    public void GetDefaultBounds_EnoughRoom_ScalesTheSizeAndKeepsThePosition(double scale)
        => WindowSizing.GetDefaultBounds(new(30, 20), new(0, 0, 3 * Width, 3 * Height), scale)
            .Should().Be(new RectInt32(30, 20, Scale(Width, scale), Scale(Height, scale)));

    [TestMethod]
    public void GetDefaultBounds_WindowWouldReachBelowTheTaskbar_MovesItUp()
        => WindowSizing.GetDefaultBounds(new(120, 90), new(0, 0, Width + 100, Height + 50), 1)
            .Should().Be(new RectInt32(100, 50, Width, Height));

    [TestMethod]
    public void GetDefaultBounds_SmallScreen_FillsTheWorkArea()
    {
        RectInt32 workArea = new(0, 0, Width, Height);

        WindowSizing.GetDefaultBounds(new(52, 52), workArea, 1.25).Should().Be(workArea);
    }

    [TestMethod]
    public void GetDefaultBounds_ScreenLeftOfThePrimaryOne_StaysOnIt()
        => WindowSizing.GetDefaultBounds(new(-30, 40), new(-2 * Width, 0, 2 * Width, 2 * Height), 1)
            .Should().Be(new RectInt32(-Width, 40, Width, Height));

    [TestMethod]
    public void GetDefaultBounds_TaskbarAtTheTop_StartsBelowIt()
        => WindowSizing.GetDefaultBounds(new(10, 0), new(0, 48, 2 * Width, 2 * Height), 1)
            .Should().Be(new RectInt32(10, 48, Width, Height));

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(2.5)]
    public void GetMinimumSize_EnoughRoom_ScalesTheSize(double scale)
        => WindowSizing.GetMinimumSize(new(0, 0, 3 * MinimumWidth, 3 * MinimumHeight), scale)
            .Should().Be(new SizeInt32(Scale(MinimumWidth, scale), Scale(MinimumHeight, scale)));

    [TestMethod]
    public void GetMinimumSize_LargeScaleOnASmallScreen_FitsTheWorkArea()
        => WindowSizing.GetMinimumSize(new(0, 0, 3 * MinimumWidth, MinimumHeight), 2)
            .Should().Be(new SizeInt32(2 * MinimumWidth, MinimumHeight));

    [TestMethod]
    public void GetMinimumSize_UnknownWorkArea_ScalesTheSize()
        => WindowSizing.GetMinimumSize(null, 2).Should().Be(new SizeInt32(2 * MinimumWidth, 2 * MinimumHeight));

    private static int Scale(int size, double scale) => (int)Math.Round(size * scale);
}
