using AppTemplate.Core.Infrastructure;
using AwesomeAssertions;
using Microsoft.UI.Xaml.Input;

namespace AppTemplate.Core.Tests.Infrastructure;

[TestClass]
public class TileLayoutTests
{
    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(2, 2)]
    [DataRow(3, 3)]
    [DataRow(5, 3)]
    [DataRow(12, 4)]
    public void Fit_WideWindow_FillsItWithBigTiles(int count, int columns)
    {
        var layout = TileLayout.Fit(count, 912, 460, 16, isPhone: false);

        layout.Columns.Should().Be(columns);
        Rows(count, layout).Should().BeLessThanOrEqualTo(3);
        TotalHeight(count, layout, 16).Should().BeLessThanOrEqualTo(460, "all tiles should show without scrolling");
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(2, 2)]
    [DataRow(5, 2)]
    [DataRow(12, 2)]
    public void Fit_Phone_HasTwoTilesInARow(int count, int columns)
    {
        var layout = TileLayout.Fit(count, 358, 700, 12, isPhone: true);

        layout.Columns.Should().Be(columns);
        layout.Height.Should().BeLessThanOrEqualTo(layout.Width);
    }

    [TestMethod]
    public void Fit_TooManyTiles_KeepsThemBigAndScrolls()
    {
        var layout = TileLayout.Fit(40, 752, 440, 16, isPhone: false);

        layout.Width.Should().BeGreaterThanOrEqualTo(TileLayout.MinimumWidth);
        layout.Height.Should().BeGreaterThanOrEqualTo(TileLayout.MinimumHeight);
        TotalHeight(40, layout, 16).Should().BeGreaterThan(440);
    }

    [TestMethod]
    [DataRow(5, 3, 2)]
    [DataRow(12, 4, 3)]
    public void Fit_LowWindow_ScrollsAsLittleAsPossible(int count, int columns, int rows)
    {
        // Such as a phone held sideways
        var layout = TileLayout.Fit(count, 752, 150, 16, isPhone: false);

        layout.Columns.Should().Be(columns);
        Rows(count, layout).Should().Be(rows);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(12)]
    public void Fit_NoRoomAtAll_StillHasASize(int count)
    {
        var layout = TileLayout.Fit(count, 0, 0, 16, isPhone: false);

        layout.Columns.Should().Be(1);
        layout.Width.Should().Be(0);
        layout.Height.Should().Be(TileLayout.MinimumHeight);
    }

    [TestMethod]
    [DataRow(390, 844, 1)]
    [DataRow(800, 600, 1)]
    [DataRow(960, 540, 1)]
    [DataRow(1440, 1080, 1.5)]
    [DataRow(1920, 1080, 2)]
    [DataRow(3840, 2160, 2)]
    public void GetMagnification_GrowsWithTheScreen(double width, double height, double expected) =>
        TileLayout.GetMagnification(width, height).Should().Be(expected);

    // Five tiles, three in a row:
    // 0 1 2
    // 3 4
    [TestMethod]
    [DataRow(0, FocusNavigationDirection.Right, 1)]
    [DataRow(2, FocusNavigationDirection.Right, 3)]
    [DataRow(4, FocusNavigationDirection.Right, 4)]
    [DataRow(4, FocusNavigationDirection.Left, 3)]
    [DataRow(3, FocusNavigationDirection.Left, 2)]
    [DataRow(0, FocusNavigationDirection.Left, 0)]
    [DataRow(1, FocusNavigationDirection.Down, 4)]
    [DataRow(2, FocusNavigationDirection.Down, 4)]
    [DataRow(4, FocusNavigationDirection.Down, 4)]
    [DataRow(4, FocusNavigationDirection.Up, 1)]
    [DataRow(1, FocusNavigationDirection.Up, null)]
    public void Move_Direction_FindsTheNextTile(int index, FocusNavigationDirection direction, int? expected) =>
        new TileLayout(3, 200, 150).Move(index, direction, 5).Should().Be(expected);

    private static int Rows(int count, TileLayout layout) => (count + layout.Columns - 1) / layout.Columns;

    private static double TotalHeight(int count, TileLayout layout, double spacing) =>
        (Rows(count, layout) * (layout.Height + spacing)) - spacing;
}
