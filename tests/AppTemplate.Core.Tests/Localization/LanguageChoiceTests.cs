using AppTemplate.Core.Services.Localization;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Services.Settings;
using AwesomeAssertions;
using Moq;

namespace AppTemplate.Core.Tests.Localization;

[TestClass]
public class LanguageChoiceTests
{
    private readonly IAppPreferences _preferences = Mock.Of<IAppPreferences>(p => p.Language == "");

    [TestMethod]
    public void Languages_AreNamedInTheirOwnLanguageAfterTheSystems()
    {
        var choice = Create("en", "cs", "pt-BR");

        choice.Languages.Should().Equal(
            new AppLanguage("", "System default"),
            new AppLanguage("cs", "Čeština"),
            new AppLanguage("en", "English"),
            new AppLanguage("pt-BR", "Português (Brasil)"));
    }

    [TestMethod]
    [DataRow(false, "en")]
    [DataRow(true, "en", "cs")]
    public void IsAvailable_OnlyWithSeveralLanguages(bool expected, params string[] languages) =>
        Create(languages).IsAvailable.Should().Be(expected);

    [TestMethod]
    [DataRow("", "")]
    [DataRow("cs", "cs")]
    [DataRow("de", "", DisplayName = "A language the app no longer has")]
    public void Selected_IsTheSavedLanguage(string saved, string expected)
    {
        _preferences.Language = saved;

        Create("en", "cs").Selected.Tag.Should().Be(expected);
    }

    [TestMethod]
    public void Selected_AnotherLanguage_IsSavedAndNeedsARestart()
    {
        var choice = Create("en", "cs");
        choice.NeedsRestart.Should().BeFalse();

        choice.Selected = choice.Languages.Single(l => l.Tag == "cs");

        _preferences.Language.Should().Be("cs");
        choice.NeedsRestart.Should().BeTrue();
    }

    [TestMethod]
    public void Selected_BackToTheOneFromTheStart_NeedsNoRestart()
    {
        _preferences.Language = "cs";
        var choice = Create("en", "cs");
        var start = choice.Selected;

        choice.Selected = choice.Languages[0];
        choice.NeedsRestart.Should().BeTrue("the system may have another language");
        choice.Selected = start;

        choice.NeedsRestart.Should().BeFalse();
    }

    [TestMethod]
    public void SavedLanguage_ThatTheAppNoLongerHas_IsForgottenForTheNextStart()
    {
        _preferences.Language = "de";

        Create("en", "cs").NeedsRestart.Should().BeTrue("this start still used it");

        _preferences.Language.Should().BeEmpty();
        Create("en", "cs").NeedsRestart.Should().BeFalse("the next start uses the system's language");
    }

    private LanguageChoice Create(params string[] languages) => FakeLanguages.Choice(_preferences, languages);
}
