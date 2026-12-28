using System.Xml.Linq;
using AppTemplate.Core.Infrastructure;
using AwesomeAssertions;
using Windows.Graphics;

namespace AppTemplate.Core.Tests.Infrastructure;

[TestClass]
public class WindowSizingTests
{
    private static readonly XNamespace _x = "http://schemas.microsoft.com/winfx/2006/xaml";

    // A 3840x2400 screen with a taskbar.
    private static readonly RectInt32 _largeWorkArea = new(0, 0, 3840, 2280);

    [TestMethod]
    [DataRow(1.0, 1180, 800)]
    [DataRow(1.5, 1770, 1200)]
    [DataRow(2.5, 2950, 2000)]
    public void GetDefaultBounds_EnoughRoom_ScalesTheSizeAndKeepsThePosition(double scale, int width, int height)
        => WindowSizing.GetDefaultBounds(new(130, 90), _largeWorkArea, scale).Should().Be(new RectInt32(130, 90, width, height));

    [TestMethod]
    public void GetDefaultBounds_WindowWouldReachBelowTheTaskbar_MovesItUp()
        => WindowSizing.GetDefaultBounds(new(1200, 600), _largeWorkArea, 2.5).Should().Be(new RectInt32(890, 280, 2950, 2000));

    [TestMethod]
    public void GetDefaultBounds_SmallScreen_FillsTheWorkArea()
        => WindowSizing.GetDefaultBounds(new(52, 52), new(0, 0, 1280, 720), 1.25).Should().Be(new RectInt32(0, 0, 1280, 720));

    [TestMethod]
    public void GetDefaultBounds_ScreenLeftOfThePrimaryOne_StaysOnIt()
        => WindowSizing.GetDefaultBounds(new(-300, 40), new(-1920, 0, 1920, 1032), 1).Should().Be(new RectInt32(-1180, 40, 1180, 800));

    [TestMethod]
    public void GetDefaultBounds_TaskbarAtTheTop_StartsBelowIt()
        => WindowSizing.GetDefaultBounds(new(10, 0), new(0, 48, 1920, 1032), 1).Should().Be(new RectInt32(10, 48, 1180, 800));

    [TestMethod]
    [DataRow(1.0, 390, 500)]
    [DataRow(2.5, 975, 1250)]
    public void GetMinimumSize_EnoughRoom_ScalesTheSize(double scale, int width, int height)
        => WindowSizing.GetMinimumSize(_largeWorkArea, scale).Should().Be(new SizeInt32(width, height));

    [TestMethod]
    public void GetMinimumSize_LargeScaleOnASmallScreen_FitsTheWorkArea()
        => WindowSizing.GetMinimumSize(new(0, 0, 1280, 672), 2).Should().Be(new SizeInt32(780, 672));

    [TestMethod]
    public void GetMinimumSize_UnknownWorkArea_ScalesTheSize()
        => WindowSizing.GetMinimumSize(null, 2).Should().Be(new SizeInt32(780, 1000));

    [TestMethod]
    public void Minimum_AllowsThePhoneLayout()
        => ((double)WindowSizing.MinimumWidth).Should().BeLessThan(GetBreakpoint("MediumWindowWidth"));

    [TestMethod]
    public void Default_ShowsTheWideLayout()
        => ((double)WindowSizing.DefaultWidth).Should().BeGreaterThanOrEqualTo(GetBreakpoint("WideWindowWidth"));

    // The widths where the shell changes are only in the styles, because XAML can't read them from C#.
    private static double GetBreakpoint(string key)
    {
        DirectoryInfo directory = new(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "version.json")))
        {
            directory = directory.Parent ?? throw new DirectoryNotFoundException("Repository root (version.json) not found.");
        }

        var styles = XDocument.Load(Path.Combine(directory.FullName, "src", "AppTemplate", "Resources", "Styles.xaml"));
        return (double)styles.Descendants().Single(e => (string?)e.Attribute(_x + "Key") == key);
    }
}
