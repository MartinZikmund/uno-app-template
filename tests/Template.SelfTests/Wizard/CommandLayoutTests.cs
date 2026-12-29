using AwesomeAssertions;
using MZikmund.UnoApp.WizardUi.Models;

namespace Template.SelfTests.Wizard;

[TestClass]
public class CommandLayoutTests
{
    [TestMethod]
    [DataRow("dotnet new mzuno-app -n MyApp --platforms desktop --sqlite false")]
    [DataRow("cd \"C:\\Apps\\my-apps\\Contoso\"")]
    [DataRow("")]
    public void Split_KeepsEveryCharacter(string line) =>
        string.Concat(CommandLayout.Split(line)).Should().Be(line, "people select it and paste it into a terminal");

    [TestMethod]
    public void Split_KeepsAnOptionWithItsValue()
    {
        CommandLayout.Split("dotnet new mzuno-app -n MyApp --platforms desktop --sqlite false").Should().Equal(
            "dotnet new mzuno-app ", "-n MyApp ", "--platforms desktop ", "--sqlite false");
    }

    [TestMethod]
    public void Gaps_FillTheLineBeforeWhatNoLongerFits()
    {
        // 40 + 1 + 30 + 1 = 72, so the third one doesn't fit, and the last two share the second line.
        CommandLayout.Gaps([40, 30, 50, 40], space: 1, available: 100).Should().Equal(0, 28, 0, 0);
    }

    [TestMethod]
    public void Gaps_WhenEverythingFits_StayZero()
    {
        CommandLayout.Gaps([40, 59], space: 1, available: 100).Should().Equal(0, 0);
    }

    [TestMethod]
    public void Gaps_AfterAPieceOfSeveralLines_StartANewLine()
    {
        CommandLayout.Gaps([10, 250, 10], space: 1, available: 100).Should().Equal(89, 100, 0);
    }
}
