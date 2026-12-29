using System.Text.RegularExpressions;
using System.Xml.Linq;
using AwesomeAssertions;
using Microsoft.UI.Xaml;

namespace AppTemplate.Core.Tests.Localization;

/// <summary>The app shows ???key??? for a text it can't find, and nothing else reports the mistake.</summary>
[TestClass]
public partial class ResourceFileTests
{
    private static readonly string _source = Path.Combine(FindRepoRoot(), "src");

    private static readonly string[] _files =
        Directory.GetFiles(Path.Combine(_source, "AppTemplate", "Strings"), "Resources.resw", SearchOption.AllDirectories);

    private static readonly Text[] _texts = [.. _files.SelectMany(LoadTexts)];

    // The heads outside Windows tell upper and lower case apart.
    private static readonly HashSet<string> _keys = [.. _texts.Select(t => t.Name)];

    [TestMethod]
    public void Keys_InEveryLanguage_AreTheSame()
    {
        var missing =
            from text in _texts.GroupBy(t => t.Name)
            where !IsOptionalPluralForm(text.Key)
            from language in _files.Select(LanguageOf).Except(text.Select(t => t.Language))
            select $"'{text.Key}' is missing in {language}";

        missing.Should().Equal([]);
    }

    [TestMethod]
    public void Keys_InOneLanguage_AreUnique()
    {
        // Windows ignores upper and lower case, so "Save" and "save" collide there.
        var repeated =
            from text in _texts.GroupBy(t => (t.Language, Name: t.Name.ToUpperInvariant()))
            where text.Count() > 1
            select $"{string.Join(" and ", text.Select(t => $"'{t.Name}'"))} are the same key in {text.Key.Language}";

        repeated.Should().Equal([]);
    }

    [TestMethod]
    public void Texts_InEveryLanguage_AreNotEmpty()
    {
        // An empty text counts as a missing one.
        var empty = _texts.Where(t => string.IsNullOrWhiteSpace(t.Value)).Select(t => $"'{t.Name}' is empty in {t.Language}");

        empty.Should().Equal([]);
    }

    [TestMethod]
    public void Placeholders_InEveryLanguage_AreTheSame()
    {
        // A plural form may leave the number out, as in "one day".
        var different =
            from text in _texts.GroupBy(t => t.Name)
            where !IsOptionalPluralForm(text.Key)
            let variants = text.GroupBy(t => Placeholders(t.Value), t => t.Language).ToList()
            where variants.Count > 1
            select $"'{text.Key}' has {string.Join(", but ", variants.Select(v => $"{v.Key} in {string.Join(", ", v)}"))}";

        different.Should().Equal([]);
    }

    [TestMethod]
    public void Keys_UsedInXaml_Exist() => UndefinedKeys("*.xaml", XamlComment(), LocalizeExtensionKey()).Should().Equal([]);

    [TestMethod]
    public void Keys_UsedInCode_Exist() => UndefinedKeys("*.cs", CodeComment(), LocalizerKey()).Should().Equal([]);

    // EnumLocalizationConverter puts its keys together at runtime. Add a row for each enum you show with it.
    [TestMethod]
    [DataRow(typeof(ElementTheme))]
    public void Keys_OfEnumValues_Exist(Type type) =>
        Enum.GetNames(type).Select(name => $"{type.Name}_{name}").Except(_keys)
            .Select(key => $"'{key}' is in no Resources.resw").Should().Equal([]);

    private static IEnumerable<string> UndefinedKeys(string files, Regex comment, Regex use)
    {
        var uses =
            (from file in Directory.EnumerateFiles(_source, files, SearchOption.AllDirectories)
             let path = Path.GetRelativePath(_source, file).Replace('\\', '/')
             where !path.Contains("/bin/") && !path.Contains("/obj/")
             from match in use.Matches(comment.Replace(File.ReadAllText(file), ""))
             from key in match.Groups["key"].Captures
             select (Key: key.Value, Path: path)).ToList();

        uses.Should().NotBeEmpty("this test would otherwise check nothing");
        return uses.Where(u => !_keys.Contains(u.Key)).Select(u => $"'{u.Key}' in {u.Path} is in no Resources.resw");
    }

    /// <summary>Languages need different plural forms: Czech has a _Few that English doesn't. All of them have _Other.</summary>
    private static bool IsOptionalPluralForm(string key) =>
        PluralForm().Match(key) is { Success: true } form && _keys.Contains($"{key[..form.Index]}_Other");

    /// <summary>The numbers only, because a date or number format may well differ between languages.</summary>
    private static string Placeholders(string text)
    {
        var numbers = Placeholder().Matches(text.Replace("{{", "").Replace("}}", "")).Select(m => $"{{{m.Groups[1].Value}}}");
        return string.Join(" ", numbers.Distinct().Order()) is { Length: > 0 } placeholders ? placeholders : "no placeholder";
    }

    private static IEnumerable<Text> LoadTexts(string file) =>
        XDocument.Load(file).Root!.Elements("data")
            .Select(e => new Text(LanguageOf(file), (string)e.Attribute("name")!, (string?)e.Element("value") ?? ""));

    private static string LanguageOf(string file) => Path.GetFileName(Path.GetDirectoryName(file))!;

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "version.json")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root (version.json) not found.");
    }

    [GeneratedRegex(@"_(Zero|One|Two|Few|Many)$")]
    private static partial Regex PluralForm();

    [GeneratedRegex(@"\{(\d+)[^{}]*\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex XamlComment();

    [GeneratedRegex(@"//.*")]
    private static partial Regex CodeComment();

    [GeneratedRegex(@":Localize\s+Key\s*=\s*[""']?(?<key>[^""'{}\s]+)")]
    private static partial Regex LocalizeExtensionKey();

    // Finds localizer["Key"], Localizer.Instance.GetString("Key") and localizer[condition ? "Key1" : "Key2"].
    [GeneratedRegex("""[Ll]ocalizer(\.Instance)?(\[|\.GetString\()\s*([^"();\]]*\?\s*"(?<key>[^"]+)"\s*:\s*)?"(?<key>[^"]+)"\s*[]),]""")]
    private static partial Regex LocalizerKey();

    private sealed record Text(string Language, string Name, string Value);
}
