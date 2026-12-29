using System.Text.RegularExpressions;
using AppTemplate.Core.Services.Localization;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Localization;

/// <summary>The checks for <see cref="PluralText"/>. An app with another helper for plural forms leaves this file out.</summary>
public partial class ResourceFileTests
{
    [TestMethod]
    public void PluralForms_InEveryLanguage_AreComplete()
    {
        var usedInCode =
            from file in Directory.EnumerateFiles(_source, "*.cs", SearchOption.AllDirectories)
            from match in PluralKey().Matches(CodeComment().Replace(File.ReadAllText(file), ""))
            select match.Groups["key"].Value;
        var keys = _texts.Where(t => IsOptionalPluralForm(t.Name)).Select(t => PluralForm().Replace(t.Name, "")).Union(usedInCode);

        MissingPluralForms(_texts, keys).Should().Equal([]);
    }

    [TestMethod]
    public void MissingPluralForms_WhenOneIsForgotten_NamesIt()
    {
        Text[] texts = [new("en", "ResourceLanguage", "en"), new("en", "Weeks_Other", "{0} weeks")];

        MissingPluralForms(texts, ["Weeks"]).Should().Equal(["'Weeks_One' is missing in en"]);
    }

    [TestMethod]
    public void PluralForms_ForSeveralNumbers_ContainTheNumber()
    {
        // "One day" may leave the number out, but _Few and _Many need what _Other has.
        var different =
            from text in _texts
            join other in _texts on (text.Language, FewOrMany().Replace(text.Name, "_Other")) equals (other.Language, other.Name)
            where text.Name != other.Name && Placeholders(text.Value) != Placeholders(other.Value)
            select $"'{text.Name}' has {Placeholders(text.Value)} in {text.Language}, but '{other.Name}' has {Placeholders(other.Value)}";

        different.Should().Equal([]);
    }

    [TestMethod]
    public void ResourceLanguage_InEveryLanguage_NamesTheFolder()
    {
        // PluralText picks its rule by this text. The folder may add a region, as in en-US.
        var wrong = _texts.Where(t => t.Name == "ResourceLanguage" && !$"{t.Language}-".StartsWith($"{t.Value}-"))
            .Select(t => $"'ResourceLanguage' is '{t.Value}' in {t.Language}");

        wrong.Should().Equal([]);
    }

    private static IEnumerable<string> MissingPluralForms(Text[] texts, IEnumerable<string> keys) =>
        from key in keys
        from language in texts.GroupBy(t => t.Language)
        from form in FormsOf(language.Single(t => t.Name == "ResourceLanguage").Value)
        where !language.Any(t => t.Name == $"{key}_{form}")
        select $"'{key}_{form}' is missing in {language.Key}";

    /// <summary>The forms that these numbers need. A million has its own in some languages, such as Spanish.</summary>
    private static IEnumerable<PluralForm> FormsOf(string language) =>
        Enumerable.Range(0, 201).Select(n => (decimal)n).Concat([1_000_000, 0.5m, 1.5m, 2.5m])
            .Select(n => PluralText.FormOf(language, n)).Distinct().Order();

    [GeneratedRegex("_(Few|Many)$")]
    private static partial Regex FewOrMany();

    [GeneratedRegex("""\.Plural\(\s*"(?<key>[^"]+)""")]
    private static partial Regex PluralKey();
}
