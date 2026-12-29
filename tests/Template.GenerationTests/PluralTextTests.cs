using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class PluralTextTests
{
    [TestMethod]
    public void CzechOff_LeavesOutItsPluralRuleAndTests()
    {
        var app = TemplateFixture.Generate("czech-plurals", "App1", "--czech", "false");

        app.Read("src/App1.Core/Services/Localization/PluralText.cs").Should().Contain("\"en\"").And.NotContain("\"cs\"").And.NotContain("#if");
        app.Read("tests/App1.Core.Tests/Localization/PluralTextTests.cs").Should().Contain("_english").And.NotContain("_czech").And.NotContain("#if");
        app.Read("docs/localization.md").Should().Contain("Weeks_One").And.NotContain("Weeks_Few").And.NotContain("#if");
    }
}
