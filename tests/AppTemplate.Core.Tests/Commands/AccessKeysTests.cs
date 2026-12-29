using AppTemplate.Core.Commands;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Commands;

[TestClass]
public class AccessKeysTests
{
    [TestMethod]
    public void Pick_TakesTheFirstLetterThatIsFree() =>
        AccessKeys.Pick(["File", "Find", "Format", "Help"]).Should().Equal("F", "I", "O", "H");

    [TestMethod]
    public void Pick_LettersNotOnEveryKeyboard_AreSkipped() =>
        AccessKeys.Pick(["Úpravy", "Šířka", "2 columns"]).Should().Equal("P", "K", "2");

    [TestMethod]
    public void Pick_NothingFree_IsEmpty() =>
        AccessKeys.Pick(["A", "A", "日本"]).Should().Equal("A", "", "");
}
