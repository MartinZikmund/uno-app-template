using System.Text.Json;
using AwesomeAssertions;
using MZikmund.UnoApp.Wizard;

namespace Template.SelfTests.Wizard;

[TestClass]
public class UpgradeNoteTests
{
    private const string _validBody = """

        ## Why
        w

        ## Who is affected
        a

        ## Steps
        s

        ## Verify
        v
        """;

    /// <summary>
    /// The features that no note adds, because they're older than the notes. Don't add to this list: a new feature needs a note.
    /// </summary>
    private static readonly string[] _featuresOlderThanTheNotes =
    [
        "http", "sqlite", "dialogs", "launcher", "rating", "share", "displayRequest", "czech", "xamlStyler", "tests", "ci",
        "packaging", "agents", "specKit", "community",
    ];

    private static string Note(string frontMatter) => $"---\n{frontMatter}\n---\n{_validBody}";

    private static UpgradeNote Parsed(string id, string features = "", string platforms = "") =>
        UpgradeNote.Parse(id, Note($"title: T\nimpact: recommended\nfeatures: [{features}]\nplatforms: [{platforms}]"));

    [TestMethod]
    public void Parse_ValidNote_ReadsFrontMatter()
    {
        var note = UpgradeNote.Parse("2026-11-08-some-change", Note("title: \"Some change\"\nimpact: breaking\nfeatures: [rating, share]\nplatforms: [android]"));

        note.Id.Should().Be("2026-11-08-some-change");
        note.Title.Should().Be("Some change");
        note.Impact.Should().Be(UpgradeImpact.Breaking);
        note.Features.Should().Equal("rating", "share");
        note.Platforms.Should().Equal("android");
        note.Body.Should().StartWith("## Why");
    }

    [TestMethod]
    public void Parse_HandlesCrLf()
    {
        var note = UpgradeNote.Parse("2026-11-08-crlf", Note("title: T\nimpact: optional").Replace("\n", "\r\n"));

        note.Impact.Should().Be(UpgradeImpact.Optional);
    }

    [TestMethod]
    [DataRow("no-front-matter", "not a note", "front matter")]
    [DataRow("2026-11-08-a", "---\nimpact: optional\n---\n", "title")]
    [DataRow("2026-11-08-a", "---\ntitle: T\n---\n", "impact")]
    [DataRow("2026-11-08-a", "---\ntitle: T\nimpact: sometimes\n---\n", "impact")]
    [DataRow("2026-11-08-a", "---\ntitle: T\nimpact: optional\n---\n## Why\nw\n", "Steps")]
    public void Parse_Invalid_ExplainsWhat(string id, string markdown, string expected)
    {
        var parse = () => UpgradeNote.Parse(id, markdown);

        parse.Should().Throw<InvalidDataException>().WithMessage($"*{expected}*");
    }

    [TestMethod]
    [DataRow("Some_Name")]
    [DataRow("26-11-08-short-year")]
    public void Parse_BadFileName_Throws(string id)
    {
        var parse = () => UpgradeNote.Parse(id, Note("title: T\nimpact: optional"));

        parse.Should().Throw<InvalidDataException>().WithMessage("*YYYY-MM-DD*");
    }

    [TestMethod]
    public void Pending_FiltersAppliedAndSortsOldestFirst()
    {
        var state = WizardTestData.State(applied: ["2026-01-02-b"]);
        UpgradeNote[] catalog = [Parsed("2026-03-01-c"), Parsed("2026-01-02-b"), Parsed("2026-01-01-a")];

        UpgradePlanner.Pending(catalog, state).Select(n => n.Id).Should().Equal("2026-01-01-a", "2026-03-01-c");
    }

    [TestMethod]
    public void Pending_AppliedOutOfOrder_StillFindsEarlierNote()
    {
        // A note that merged late but is dated early must not be skipped.
        var state = WizardTestData.State(applied: ["2026-06-01-later"]);

        UpgradePlanner.Pending([Parsed("2026-01-01-earlier")], state).Should().ContainSingle();
    }

    [TestMethod]
    public void Pending_SkipsFeaturesTheAppDoesNotHave()
    {
        var state = WizardTestData.State(on: ["share"]);
        UpgradeNote[] catalog = [Parsed("2026-01-01-rating", features: "rating"), Parsed("2026-01-02-share", features: "share"), Parsed("2026-01-03-all")];

        UpgradePlanner.Pending(catalog, state).Select(n => n.Id).Should().Equal("2026-01-02-share", "2026-01-03-all");
    }

    [TestMethod]
    public void Pending_SkipsPlatformsTheAppDoesNotHave()
    {
        var state = WizardTestData.State(platforms: "windows");
        UpgradeNote[] catalog = [Parsed("2026-01-01-android", platforms: "android"), Parsed("2026-01-02-windows", platforms: "windows, ios")];

        UpgradePlanner.Pending(catalog, state).Select(n => n.Id).Should().Equal("2026-01-02-windows");
    }

    [TestMethod]
    public void State_RoundTrips()
    {
        var state = WizardTestData.State(applied: ["2026-01-01-a"]);

        var parsed = TemplateState.Parse(state.ToJson());

        parsed.Name.Should().Be("Contoso");
        parsed.HasOption("rating").Should().BeTrue();
        parsed.Platforms.Should().BeEquivalentTo("android", "windows");
        parsed.AppliedUpgrades.Should().Equal("2026-01-01-a");
    }

    [TestMethod]
    public void State_ToJson_HasTheSameFieldsAsANewAppsFile()
    {
        using var newApps = JsonDocument.Parse(File.ReadAllText(Path.Combine(WizardTestData.RepoRoot, "template", "overlay", TemplateState.FileName)));

        using var written = JsonDocument.Parse(WizardTestData.State().ToJson());

        FieldNames(written).Should().Equal(FieldNames(newApps));
    }

    [TestMethod]
    public void State_FileWithTheOldExtraPlatformsList_IsReadFromItsOptionsAndCleanedUp()
    {
        // Earlier tool versions added the last list. This one was edited by hand since, so the two disagree.
        var state = TemplateState.Parse(
            """
            {
              "template": "MZikmund.UnoApp.Templates",
              "templateVersion": "0.1.5",
              "upgradesUrl": null,
              "name": "Contoso",
              "options": { "platforms": "android|windows", "share": "True" },
              "appliedUpgrades": [ "2026-01-01-a" ],
              "platforms": [ "wasm" ]
            }
            """);

        state.Platforms.Should().BeEquivalentTo("android", "windows");
        state.AppliedUpgrades.Should().Equal("2026-01-01-a");
        using var written = JsonDocument.Parse(state.MarkApplied(["2026-01-02-b"]).ToJson());
        FieldNames(written).Should().NotContain("platforms");
        written.RootElement.GetProperty("options").GetProperty("platforms").GetString().Should().Be("android|windows");
    }

    [TestMethod]
    public void State_MarkApplied_AddsWithoutDuplicates()
    {
        var state = WizardTestData.State(applied: ["2026-01-02-b"]);

        var updated = state.MarkApplied(["2026-01-01-a", "2026-01-02-b"]);

        updated.AppliedUpgrades.Should().Equal("2026-01-01-a", "2026-01-02-b");
    }

    [TestMethod]
    public void State_ToDotnetNewOptionArguments_RegeneratesChoices()
    {
        var state = WizardTestData.State(platforms: "windows|desktop", on: ["share"]);

        var arguments = state.ToDotnetNewOptionArguments(WizardTestData.RealManifest());

        string.Join(' ', arguments).Should().Contain("--platforms desktop --platforms windows")
            .And.Contain("--rating false")
            .And.Contain("--share true");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("top")]
    public void State_ToDotnetNewOptionArguments_KeepsTheShell(string? shell)
    {
        var state = WizardTestData.State();
        if (shell is not null)
        {
            state = state with { Options = new Dictionary<string, string>(state.Options) { ["shell"] = shell } };
        }

        var arguments = state.ToDotnetNewOptionArguments(WizardTestData.RealManifest());

        // Apps from before the choice existed have the default one.
        if (shell is null)
        {
            arguments.Should().NotContain("--shell");
        }
        else
        {
            arguments.Should().ContainInOrder("--shell", shell);
        }
    }

    [TestMethod]
    public void State_ToDotnetNewOptionArguments_SkipsOptionsFromAnotherVersion()
    {
        var state = WizardTestData.State() with { Options = new Dictionary<string, string> { ["retiredFeature"] = "True" } };

        state.ToDotnetNewOptionArguments(WizardTestData.RealManifest()).Should().BeEmpty();
    }

    [TestMethod]
    public void State_ToDotnetNewOptionArguments_SkipsChoicesFromAnotherVersion()
    {
        var state = WizardTestData.State() with
        {
            Options = new Dictionary<string, string> { ["platforms"] = "desktop|watch", ["shell"] = "from-the-future" },
        };

        state.ToDotnetNewOptionArguments(WizardTestData.RealManifest()).Should().Equal("--platforms", "desktop");
    }

    [TestMethod]
    [DataRow("platforms", "desktop|watch", "'watch'*platforms*android, *desktop*")]
    [DataRow("shell", "topp", "'topp'*shell*left, top*")]
    public void State_Validate_NamesTheUnknownValueAndTheValidOnes(string option, string value, string message)
    {
        var state = WizardTestData.State() with { Options = new Dictionary<string, string> { [option] = value } };

        state.Validate(WizardTestData.RealManifest()).Should().ContainSingle()
            .Which.Should().Match("*" + message).And.Contain(TemplateState.FileName);
    }

    [TestMethod]
    [DataRow("platforms", "desktop|windows")]
    [DataRow("shell", "top")]
    [DataRow("shell", "")]
    [DataRow("retiredChoice", "anything")]
    public void State_Validate_WhatTheTemplateHasOrNoLongerAsks_IsFine(string option, string value)
    {
        var state = WizardTestData.State() with { Options = new Dictionary<string, string> { [option] = value } };

        state.Validate(WizardTestData.RealManifest()).Should().BeEmpty();
    }

    [TestMethod]
    public void RealNotes_AllParseAndReferenceRealFeaturesAndPlatforms()
    {
        var manifest = WizardTestData.RealManifest();

        var notes = RealNotes();

        notes.Should().NotBeEmpty();
        foreach (var note in notes)
        {
            note.Features.Should().OnlyContain(feature => manifest.Features.Any(f => f.Id == feature), $"{note.Id} must use feature ids from wizard.json");
            note.Platforms.Should().OnlyContain(platform => manifest.Platforms.Any(p => p.Id == platform), $"{note.Id} must use platform ids");
        }
    }

    /// <summary>An app from before a feature doesn't have it, so a note that lists the feature stays hidden from that app.</summary>
    [TestMethod]
    public void RealNotes_EveryNewerFeature_IsOfferedToAppsWithoutIt()
    {
        var notes = RealNotes();
        var newerFeatures = WizardTestData.RealManifest().Features.Select(feature => feature.Id).Except(_featuresOlderThanTheNotes);

        // The note that adds a feature also says how to record it in the state file, which tells it from any other note.
        var notOffered = newerFeatures.Where(id => !notes.Any(note => !note.Features.Contains(id) && note.Body.Contains($"\"{id}\": \"True\"")));

        notOffered.Should().BeEmpty("each needs a note that doesn't list it under features and says what to set in .template-state.json");
    }

    private static List<UpgradeNote> RealNotes() =>
        [.. Directory.GetFiles(Path.Combine(WizardTestData.RepoRoot, "docs", "upgrades"), "*.md")
            .Where(file => Path.GetFileName(file) is not ("README.md" or "_TEMPLATE.md"))
            .Select(file => UpgradeNote.Parse(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)))];

    private static IEnumerable<string> FieldNames(JsonDocument document) => document.RootElement.EnumerateObject().Select(property => property.Name);
}
