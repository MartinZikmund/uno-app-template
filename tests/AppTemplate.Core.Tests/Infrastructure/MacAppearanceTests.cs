using AppTemplate.Core.Infrastructure;
using AwesomeAssertions;
using Microsoft.UI.Xaml;

namespace AppTemplate.Core.Tests.Infrastructure;

[TestClass]
public class MacAppearanceTests
{
    [TestMethod]
    public void AppearanceName_SystemTheme_LeavesTheAppearanceToTheSystem()
        => MacAppearance.AppearanceName(ElementTheme.Default).Should().BeNull("a fixed one stops the app from following the system theme");

    [TestMethod]
    [DataRow(ElementTheme.Light, "NSAppearanceNameAqua")]
    [DataRow(ElementTheme.Dark, "NSAppearanceNameDarkAqua")]
    public void AppearanceName_ChosenTheme_IsTheMatchingAppearance(ElementTheme theme, string expected)
        => MacAppearance.AppearanceName(theme).Should().Be(expected);
}
