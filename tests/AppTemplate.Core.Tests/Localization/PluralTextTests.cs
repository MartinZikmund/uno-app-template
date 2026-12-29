using System.Globalization;
using AppTemplate.Core.Services.Localization;
using AppTemplate.Core.Tests.Fakes;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Localization;

[TestClass]
public class PluralTextTests
{
    private static readonly Dictionary<string, string> _english = new()
    {
        ["ResourceLanguage"] = "en",
        ["Weeks_One"] = "{0} week",
        ["Weeks_Other"] = "{0:#,0.##} weeks",
    };

    //#if (czech)
    private static readonly Dictionary<string, string> _czech = new()
    {
        ["ResourceLanguage"] = "cs",
        ["Weeks_One"] = "{0} týden",
        ["Weeks_Few"] = "{0} týdny",
        ["Weeks_Many"] = "{0} týdne",
        ["Weeks_Other"] = "{0:N0} týdnů",
    };
    //#endif

    // The rows are strings because an attribute can't hold a decimal, and because "1" and "1.0" differ.
    [TestMethod]
    [DataRow("0", "0 weeks")]
    [DataRow("1", "1 week")]
    [DataRow("2", "2 weeks")]
    [DataRow("4", "4 weeks")]
    [DataRow("5", "5 weeks")]
    [DataRow("11", "11 weeks")]
    [DataRow("21", "21 weeks")]
    [DataRow("22", "22 weeks")]
    [DataRow("100", "100 weeks")]
    [DataRow("101", "101 weeks")]
    [DataRow("1234567", "1,234,567 weeks")]
    [DataRow("-1", "-1 week")]
    [DataRow("-2", "-2 weeks")]
    [DataRow("0.5", "0.5 weeks")]
    [DataRow("1.5", "1.5 weeks")]
    public void Plural_InEnglish_PicksTheForm(string count, string expected) =>
        PluralIn("en", _english, count).Should().Be(expected);

    //#if (czech)
    [TestMethod]
    [DataRow("0", "0 týdnů")]
    [DataRow("1", "1 týden")]
    [DataRow("2", "2 týdny")]
    [DataRow("4", "4 týdny")]
    [DataRow("5", "5 týdnů")]
    [DataRow("11", "11 týdnů")]
    [DataRow("21", "21 týdnů")]
    [DataRow("22", "22 týdnů")]
    [DataRow("100", "100 týdnů")]
    [DataRow("101", "101 týdnů")]
    [DataRow("1234567", "1\u00A0234\u00A0567 týdnů")]
    [DataRow("-1", "-1 týden")]
    [DataRow("-3", "-3 týdny")]
    [DataRow("-5", "-5 týdnů")]
    [DataRow("0.5", "0,5 týdne")]
    [DataRow("1.0", "1,0 týdne")]
    [DataRow("1.5", "1,5 týdne")]
    [DataRow("2.5", "2,5 týdne")]
    public void Plural_InCzech_PicksTheForm(string count, string expected) =>
        PluralIn("cs", _czech, count).Should().Be(expected);

    [TestMethod]
    public void Plural_WhenTheDeviceUsesAnotherLanguage_FollowsTheTexts() =>
        PluralIn("en", _czech, "3").Should().Be("3 týdny");
    //#endif

    [TestMethod]
    public void Plural_WhenTheAppHasNoTextsInTheDeviceLanguage_StillPicksTheForm() =>
        PluralIn("de", _english, "1").Should().Be("1 week");

    [TestMethod]
    public void Plural_WithAMissingForm_ShowsTheOtherForm()
    {
        Dictionary<string, string> texts = new(_english);
        texts.Remove("Weeks_One");

        PluralIn("en", texts, "1").Should().Be("1 weeks");
    }

    [TestMethod]
    public void Plural_WithoutAnyForm_ShowsTheKey() =>
        PluralIn("en", new() { ["ResourceLanguage"] = "en" }, "1").Should().Be("Weeks_Other");

    [TestMethod]
    public void Plural_InALanguageWithoutARule_NamesTheLanguage()
    {
        Dictionary<string, string> texts = new(_english) { ["ResourceLanguage"] = "xx" };

        FluentActions.Invoking(() => PluralIn("en", texts, "1")).Should().Throw<NotSupportedException>().WithMessage("*'xx'*");
    }

    private static string PluralIn(string deviceLanguage, Dictionary<string, string> texts, string count)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(deviceLanguage);
            return new FakeStringLocalizer(texts).Plural("Weeks", decimal.Parse(count, CultureInfo.InvariantCulture));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
