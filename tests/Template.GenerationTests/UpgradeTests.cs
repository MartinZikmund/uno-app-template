using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>Runs the real tool against a real app, with a second template version made by editing the real package.</summary>
[TestClass]
public class UpgradeTests
{
    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    private static string Tool(string workingDirectory, params string[] arguments) =>
        TemplateFixture.Run("dotnet", [_tool, .. arguments], workingDirectory);

    private static string ToolWithEnvironment(string workingDirectory, Dictionary<string, string> environment, params string[] arguments) =>
        TemplateFixture.Run("dotnet", [_tool, .. arguments], workingDirectory, environment);

    private static GeneratedApp CreateApp(string scenario, params string[] options)
    {
        var path = Path.Combine(TemplateFixture.WorkRoot, scenario);
        Tool(TemplateFixture.WorkRoot, ["new", "ContosoNotes", "-o", path, "--yes", "--template-source", TemplateFixture.PackagePath, .. options]);
        return new GeneratedApp(path, "ContosoNotes");
    }

    private static void Commit(GeneratedApp app, string message)
    {
        TemplateFixture.Run("git", ["add", "-A"], app.Root);
        TemplateFixture.Run("git", ["-c", "user.name=T", "-c", "user.email=t@example.com", "commit", "-q", "-m", message], app.Root);
    }

    /// <summary>A "next version" of the template: the same package with some files changed.</summary>
    private static string NextVersion(string scenario, Dictionary<string, Func<string, string?>> edits, Dictionary<string, string>? additions = null)
    {
        var path = Path.Combine(TemplateFixture.WorkRoot, $"{scenario}-next.nupkg");
        File.Copy(TemplateFixture.PackagePath, path);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Update);
        foreach (var (entryPath, edit) in edits)
        {
            var name = $"content/UnoApp/{entryPath}";
            var entry = archive.GetEntry(name) ?? throw new FileNotFoundException(name);
            string text;
            using (StreamReader reader = new(entry.Open()))
            {
                text = reader.ReadToEnd();
            }

            entry.Delete();
            if (edit(text) is { } edited)
            {
                using StreamWriter writer = new(archive.CreateEntry(name).Open());
                writer.Write(edited);
            }
        }

        foreach (var (entryPath, text) in additions ?? [])
        {
            using StreamWriter writer = new(archive.CreateEntry($"content/UnoApp/{entryPath}").Open());
            writer.Write(text);
        }

        return path;
    }

    [TestMethod]
    public void New_CreatesARepositoryWithACleanStart()
    {
        var app = CreateApp("tool-new", "--without", "rating", "--platforms", "desktop");

        app.Exists(".git").Should().BeTrue();
        app.Exists("src/ContosoNotes/Services/Rating").Should().BeFalse();
        TemplateFixture.Run("git", ["log", "--oneline"], app.Root).Should().Contain("create app");
        TemplateFixture.Run("git", ["status", "--porcelain"], app.Root).Trim().Should().BeEmpty();
    }

    /// <summary>The package's files need converting with one of the two settings, depending on where it was packed.</summary>
    [TestMethod]
    [DataRow("true")]
    [DataRow("input")]
    public void New_GitRefusesToConvertLineEndings_StillCommits(string autocrlf)
    {
        var output = NewWithGitConfig($"safecrlf-{autocrlf}", $"[core]\n\tautocrlf = {autocrlf}\n\tsafecrlf = true\n", out var app);

        output.Should().NotContain("first commit");
        TemplateFixture.Run("git", ["log", "--oneline"], app.Root).Should().Contain("create app");
    }

    [TestMethod]
    public void New_GitCannotAddTheFiles_ShowsWhatGitSaid()
    {
        var attributes = Path.Combine(TemplateFixture.WorkRoot, "broken.gitattributes");
        File.WriteAllText(attributes, "* filter=broken\n");

        var output = NewWithGitConfig(
            "broken-filter",
            $"[core]\n\tattributesFile = {attributes.Replace('\\', '/')}\n[filter \"broken\"]\n\tclean = false\n\trequired = true\n",
            out _);

        output.Should().Contain("clean filter 'broken' failed").And.NotContain("user.name");
    }

    private static string NewWithGitConfig(string scenario, string config, out GeneratedApp app)
    {
        app = new(Path.Combine(TemplateFixture.WorkRoot, $"tool-{scenario}"), "ContosoNotes");
        var configFile = Path.Combine(TemplateFixture.WorkRoot, $"{scenario}.gitconfig");
        File.WriteAllText(configFile, config);
        return ToolWithEnvironment(
            TemplateFixture.WorkRoot,
            new() { ["GIT_CONFIG_GLOBAL"] = configFile },
            "new", "ContosoNotes", "-o", app.Root, "--yes", "--platforms", "desktop", "--template-source", TemplateFixture.PackagePath);
    }

    [TestMethod]
    public void New_RefusesANonEmptyFolder()
    {
        var path = Path.Combine(TemplateFixture.WorkRoot, "tool-occupied");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "precious.txt"), "keep me");

        var act = () => Tool(TemplateFixture.WorkRoot, "new", "ContosoNotes", "-o", path, "--yes", "--template-source", TemplateFixture.PackagePath);

        act.Should().Throw<InvalidOperationException>().WithMessage("*isn't empty*");
        File.ReadAllText(Path.Combine(path, "precious.txt")).Should().Be("keep me");
    }

    [TestMethod]
    public void Upgrade_FreshApp_HasNothingPending()
    {
        var app = CreateApp("tool-fresh");

        Tool(app.Root, "upgrade").Should().Contain("Nothing pending");
    }

    [TestMethod]
    public void Upgrade_ListsOnlyWhatApplies_AndRecordsProgress()
    {
        var app = CreateApp("tool-pending", "--without", "worktree-identity");
        var statePath = app.Path(".template-state.json");

        // Pretend the app predates every note.
        var state = File.ReadAllText(statePath);
        using (var document = JsonDocument.Parse(state))
        {
            var applied = document.RootElement.GetProperty("appliedUpgrades").EnumerateArray().Select(e => $"\"{e.GetString()}\"");
            File.WriteAllText(statePath, state.Replace(string.Join(", ", applied), ""));
        }

        var list = Tool(app.Root, "upgrade");
        list.Should().Contain("2026-11-08-template-state-file");
        list.Should().NotContain("2026-09-06-worktree-identity", "this app turned that feature off");

        Tool(app.Root, "upgrade", "--show", "2026-11-08-template-state-file").Should().Contain("## Steps");

        Tool(app.Root, "upgrade", "--mark-applied", "2026-11-08-template-state-file");
        Tool(app.Root, "upgrade").Should().NotContain("2026-11-08-template-state-file");

        var json = Tool(app.Root, "upgrade", "--json");
        using var pending = JsonDocument.Parse(json);
        pending.RootElement.EnumerateArray().Select(n => n.GetProperty("id").GetString()).Should().Contain("2026-05-28-versioning-model");
    }

    [TestMethod]
    public void Upgrade_MarkApplied_RejectsUnknownNote()
    {
        var app = CreateApp("tool-unknown");

        var act = () => Tool(app.Root, "upgrade", "--mark-applied", "2099-01-01-nope");

        act.Should().Throw<InvalidOperationException>().WithMessage("*2099-01-01-nope*");
    }

    [TestMethod]
    public void Patch_MergesTemplateChangesAroundTheAppsOwnEdits()
    {
        var app = CreateApp("tool-merge", "--platforms", "desktop", "--title", "Contoso Notes", "--app-id", "com.contoso.notes", "--without", "rating");

        // The app's own change, far from what the template will touch.
        var code = app.Path("src/ContosoNotes/App.xaml.cs");
        File.WriteAllText(code, File.ReadAllText(code).Replace("public App()", "// The app's own comment\n    public App()"));
        Commit(app, "app change");

        var next = NextVersion(
            "merge",
            new()
            {
                ["src/AppTemplate/App.xaml.cs"] = text => text.Replace("private static void ConfigureLogging", "// From the new template\n    private static void ConfigureLogging"),
            },
            new() { ["src/AppTemplate/Services/NewFromTemplate.cs"] = "namespace AppTemplate.Services;\n\npublic sealed class NewFromTemplate;\n" });

        var output = Tool(app.Root, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", next);

        output.Should().Contain("cleanly");
        var merged = File.ReadAllText(code);
        merged.Should().Contain("The app's own comment").And.Contain("From the new template");
        app.Exists("src/ContosoNotes/Services/NewFromTemplate.cs").Should().BeTrue("new files arrive under the app's own name");
        app.Read("src/ContosoNotes/Services/NewFromTemplate.cs").Should().Contain("namespace ContosoNotes.Services");
        app.Read("src/ContosoNotes/ContosoNotes.csproj").Should().Contain("com.contoso.notes", "the app's identity must survive");
        app.Exists("src/ContosoNotes/Services/Rating").Should().BeFalse("a feature the app dropped must not come back");
    }

    [TestMethod]
    public void Patch_ConflictingEdit_LeavesMarkersAndNamesTheFile()
    {
        var app = CreateApp("tool-conflict", "--platforms", "desktop");
        var mainView = app.Path("src/ContosoNotes/Views/MainView.xaml");
        File.WriteAllText(mainView, File.ReadAllText(mainView).Replace("Hello Uno Platform!", "Hello from the app"));
        Commit(app, "app change");

        var next = NextVersion("conflict", new()
        {
            ["src/AppTemplate/Views/MainView.xaml"] = text => text.Replace("Hello Uno Platform!", "Hello from the template"),
        });

        var output = Tool(app.Root, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", next);

        output.Should().Contain("conflict").And.Contain("MainView.xaml");
        File.ReadAllText(mainView).Should().Contain("<<<<<<<").And.Contain("Hello from the app").And.Contain("Hello from the template");
    }

    private static readonly Dictionary<string, Func<string, string?>> _appCodeEdit = new()
    {
        ["src/AppTemplate/App.xaml.cs"] = text => text.Replace("private static void ConfigureLogging", "// From the new template\n    private static void ConfigureLogging"),
    };

    /// <summary>The files the tool lists as skipped, with the reason.</summary>
    private static IEnumerable<string> Skipped(string output) =>
        output.Split('\n').Select(line => line.TrimEnd())
            .SkipWhile(line => !line.StartsWith("Skipped")).Skip(1)
            .TakeWhile(line => line.StartsWith("  ")).Select(line => line.Trim());

    private static string Patch(GeneratedApp app, string next) =>
        Tool(app.Root, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", next);

    [TestMethod]
    public void Patch_AppInASubfolderOfItsRepository_ReallyChangesFiles()
    {
        // git apply exits 0 and silently skips paths outside the current folder.
        var repository = Path.Combine(TemplateFixture.WorkRoot, "tool-mono");
        var path = Path.Combine(repository, "apps", "ContosoNotes");
        Tool(TemplateFixture.WorkRoot, "new", "ContosoNotes", "-o", path, "--yes", "--no-git", "--platforms", "desktop", "--template-source", TemplateFixture.PackagePath);
        TemplateFixture.Run("git", ["init", "-q"], repository);
        TemplateFixture.Run("git", ["add", "-A"], repository);
        TemplateFixture.Run("git", ["commit", "-q", "-m", "monorepo"], repository);
        GeneratedApp app = new(path, "ContosoNotes");

        Patch(app, NextVersion("mono", _appCodeEdit));

        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template");
    }

    [TestMethod]
    public void Patch_AppDeletedAFileTheTemplateChanged_SkipsItAndMergesTheRest()
    {
        var app = CreateApp("tool-deleted", "--platforms", "desktop");
        File.Delete(app.Path("src/ContosoNotes/Views/MainView.xaml"));
        Commit(app, "remove the sample page");
        Dictionary<string, Func<string, string?>> edits = new(_appCodeEdit)
        {
            ["src/AppTemplate/Views/MainView.xaml"] = text => text.Replace("Hello Uno Platform!", "Hello from the template"),
        };

        var output = Patch(app, NextVersion("deleted", edits));

        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template");
        app.Exists("src/ContosoNotes/Views/MainView.xaml").Should().BeFalse("the app removed it on purpose");
        output.Should().Contain("MainView.xaml").And.Contain("Skipped");
    }

    [TestMethod]
    public void Patch_AppEditedAFileTheTemplateDeleted_KeepsItAndMergesTheRest()
    {
        var app = CreateApp("tool-kept", "--platforms", "desktop");
        var share = app.Path("src/ContosoNotes/Services/ShareService.cs");
        File.WriteAllText(share, File.ReadAllText(share) + "\n// the app's own change\n");
        Commit(app, "customize share");
        Dictionary<string, Func<string, string?>> edits = new(_appCodeEdit)
        {
            ["src/AppTemplate/Services/ShareService.cs"] = _ => null,
        };

        var output = Patch(app, NextVersion("kept", edits));

        File.ReadAllText(share).Should().Contain("the app's own change");
        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template");
        output.Should().Contain("ShareService.cs").And.Contain("Skipped");
    }

    [TestMethod]
    public void Patch_AppMovedAFileTheTemplateMovesToo_PointsAtTheOldPlace()
    {
        var app = CreateApp("tool-moved", "--platforms", "desktop");
        Directory.CreateDirectory(app.Path("src/ContosoNotes/Sharing"));
        File.Move(app.Path("src/ContosoNotes/Services/ShareService.cs"), app.Path("src/ContosoNotes/Sharing/ShareService.cs"));
        Commit(app, "move share");

        var output = Patch(app, NextVersion(
            "moved",
            new() { ["src/AppTemplate/Services/ShareService.cs"] = _ => null },
            new() { ["src/AppTemplate/Services/Share/ShareService.cs"] = "namespace AppTemplate.Services;\n\npublic sealed class ShareService;\n" }));

        // The class exists twice now, so the owner has to hear about it.
        app.Exists("src/ContosoNotes/Services/Share/ShareService.cs").Should().BeTrue();
        app.Exists("src/ContosoNotes/Sharing/ShareService.cs").Should().BeTrue();
        Skipped(output).Should().Equal("src/ContosoNotes/Services/ShareService.cs: the template removed it, and your app no longer has it there");
    }

    [TestMethod]
    public void Patch_FileTheTemplateDeletedAndTheAppKept_IsDeleted()
    {
        var app = CreateApp("tool-removed", "--platforms", "desktop");

        Patch(app, NextVersion("removed", new() { ["src/AppTemplate/Services/ShareService.cs"] = _ => null }));

        app.Exists("src/ContosoNotes/Services/ShareService.cs").Should().BeFalse();
    }

    [TestMethod]
    public void Patch_HostileGlobalGitConfig_StillWorks()
    {
        var app = CreateApp("tool-globalconfig", "--platforms", "desktop");
        var hooks = Path.Combine(TemplateFixture.WorkRoot, "hostile-hooks");
        Directory.CreateDirectory(hooks);
        File.WriteAllText(Path.Combine(hooks, "pre-commit"), "#!/bin/sh\nexit 1\n");
        var config = Path.Combine(TemplateFixture.WorkRoot, "hostile.gitconfig");
        File.WriteAllText(config, $"[diff]\n\tnoprefix = true\n[commit]\n\tgpgsign = true\n[core]\n\thooksPath = {hooks.Replace('\\', '/')}\n");

        ToolWithEnvironment(
            app.Root,
            new() { ["GIT_CONFIG_GLOBAL"] = config },
            "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", NextVersion("globalconfig", _appCodeEdit));

        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template");
    }

    [TestMethod]
    public void Patch_AppUsesGitAttributes_DoesNotConflictOnLineEndings()
    {
        var app = CreateApp("tool-attributes", "--platforms", "desktop");
        TemplateFixture.Run("git", ["config", "core.autocrlf", "false"], app.Root);
        File.WriteAllText(app.Path(".gitattributes"), "* text=auto\n");
        TemplateFixture.Run("git", ["add", "--renormalize", "."], app.Root);
        Commit(app, "normalize");

        var output = Patch(app, NextVersion("attributes", _appCodeEdit));

        output.Should().Contain("cleanly");
        app.Read("src/ContosoNotes/App.xaml.cs").Should().NotContain("<<<<<<<");
    }

    /// <summary>Neither the attributes nor the settings say what git has, because files committed earlier stay as they were.</summary>
    [TestMethod]
    [DataRow("crlf-own", "\r\n", "i/crlf", "*.md diff=markdown\n")]
    [DataRow("crlf-auto", "\r\n", "i/crlf", "* text=auto\n")]
    [DataRow("lf-own", "\n", "i/lf", "*.md diff=markdown\n")]
    [DataRow("mostly-crlf", "\r\n", "i/mixed", "*.md diff=markdown\n")]
    [DataRow("mostly-lf", "\n", "i/mixed", "*.md diff=markdown\n")]
    public void Patch_AnyLineEndingInGit_KeepsItWithoutConflicts(string scenario, string lineEnding, string inGit, string attributes)
    {
        var app = CreateApp($"tool-{scenario}", "--platforms", "desktop");
        TemplateFixture.Run("git", ["config", "core.autocrlf", "false"], app.Root);
        TemplateFixture.Run("git", ["rm", "--quiet", ".gitattributes"], app.Root);
        foreach (var file in app.TextFiles())
        {
            // Latin-1 keeps every byte as it is, byte order marks included.
            var text = File.ReadAllText(app.Path(file), Encoding.Latin1).Replace("\r\n", "\n").Replace("\n", lineEnding);
            if (inGit == "i/mixed" && file is ("src/ContosoNotes/App.xaml.cs" or "docs/building.md"))
            {
                // The first line gets the other ending.
                var first = text.IndexOf(lineEnding, StringComparison.Ordinal);
                text = text[..first] + (lineEnding == "\n" ? "\r\n" : "\n") + text[(first + lineEnding.Length)..];
            }

            File.WriteAllText(app.Path(file), text, Encoding.Latin1);
        }

        Commit(app, "line endings");
        File.WriteAllText(app.Path(".gitattributes"), attributes);
        Commit(app, "attributes");

        // The new package was packed on another system, which changes nothing but the line endings of this file.
        Dictionary<string, Func<string, string?>> edits = new(_appCodeEdit)
        {
            ["docs/building.md"] = text => text.Contains('\r') ? text.Replace("\r\n", "\n") : text.Replace("\n", "\r\n"),
        };
        var output = Patch(app, NextVersion(scenario, edits));

        output.Should().Contain("cleanly (1 files)");
        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template" + lineEnding);
        TemplateFixture.Run("git", ["ls-files", "--eol", "src/ContosoNotes/App.xaml.cs"], app.Root).Trim().Should().StartWith(inGit + " ");
    }

    /// <summary>
    /// Git writes names as UTF-8, and a console on Windows has a code page. Read with the Japanese one, the last two files
    /// have the same name, and the app's folder doesn't exist.
    /// </summary>
    [TestMethod]
    public void Patch_NamesOutsideAscii_DoNotStopIt()
    {
        var app = CreateApp("tool-příliš", "--platforms", "desktop");
        foreach (var name in new[] { "příliš žluťoučký", "あ", "い" })
        {
            File.WriteAllText(app.Path($"docs/{name}.md"), "The app's own file");
        }

        Commit(app, "own files");
        string[] upgrade = ["dotnet", _tool, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", NextVersion("names-ascii", _appCodeEdit)];

        var output = OperatingSystem.IsWindows()
            ? TemplateFixture.Run("cmd", ["/d", "/c", "chcp", "932", ">nul", "&", .. upgrade], app.Root, ownConsole: true)
            : TemplateFixture.Run(upgrade[0], upgrade[1..], app.Root);

        output.Should().Contain("cleanly (1 files)");
        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template");
    }

    [TestMethod]
    public void Patch_ConflictList_HasOnlyRealFileNames()
    {
        var app = CreateApp("tool-names", "--platforms", "desktop");
        var mainView = app.Path("src/ContosoNotes/Views/MainView.xaml");
        File.WriteAllText(mainView, File.ReadAllText(mainView).Replace("Hello Uno Platform!", "Hello from the app"));
        Commit(app, "app change");

        var output = Patch(app, NextVersion("names", new()
        {
            ["src/AppTemplate/Views/MainView.xaml"] = text => text.Replace("Hello Uno Platform!", "Hello from the template"),
        }));

        output.Should().NotContain("warning:");
    }

    [TestMethod]
    public void Patch_OlderToolThanTheApp_RefusesToGoBackwards()
    {
        var app = CreateApp("tool-downgrade", "--platforms", "desktop");
        var state = app.Path(".template-state.json");
        File.WriteAllText(state, Regex.Replace(File.ReadAllText(state), "\"templateVersion\": \"[^\"]+\"", "\"templateVersion\": \"99.0.0\"")
            .Replace("\"shell\": \"left\"", "\"shell\": \"from-the-future\""));
        Commit(app, "from the future");

        var act = () => Patch(app, TemplateFixture.PackagePath);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Update the tool*", "that's also why it doesn't know the shell");
    }

    [TestMethod]
    public void New_GitHasNoIdentity_WarnsInsteadOfPretendingItCommitted()
    {
        var path = Path.Combine(TemplateFixture.WorkRoot, "tool-noidentity");
        var config = Path.Combine(TemplateFixture.WorkRoot, "noidentity.gitconfig");
        File.WriteAllText(config, "[user]\n\tuseConfigOnly = true\n");

        var output = ToolWithEnvironment(
            TemplateFixture.WorkRoot,
            new()
            {
                ["GIT_CONFIG_GLOBAL"] = config,
                ["GIT_AUTHOR_NAME"] = "",
                ["GIT_AUTHOR_EMAIL"] = "",
                ["GIT_COMMITTER_NAME"] = "",
                ["GIT_COMMITTER_EMAIL"] = "",
            },
            "new", "ContosoNotes", "-o", path, "--yes", "--platforms", "desktop", "--template-source", TemplateFixture.PackagePath);

        output.Should().Contain("first commit");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Patch_OptionTheOldTemplateDoesNotKnow_MergesAndRecordsIt(bool recorded)
    {
        var scenario = recorded ? "option-recorded" : "option-missing";
        var app = CreateApp($"tool-{scenario}", "--platforms", "desktop");
        if (!recorded)
        {
            var state = app.Path(".template-state.json");
            File.WriteAllText(state, File.ReadAllText(state).Replace("\"shell\": \"left\",", ""));
            Commit(app, "from before the choice of a shell");
        }

        // The old template has everything, except that its choice of a shell goes by another name.
        var old = NextVersion($"{scenario}-old", new()
        {
            [".template.config/template.json"] = text => text.Replace("\"shell\": {", "\"formerShell\": {").Replace("(shell ==", "(formerShell =="),
            [".template.config/dotnetcli.host.json"] = text => text.Replace("\"shell\": {", "\"formerShell\": {").Replace("\"longName\": \"shell\"", "\"longName\": \"former-shell\""),
        });

        var output = Tool(app.Root, "upgrade", "--patch", "--from-source", old, "--template-source", NextVersion(scenario, _appCodeEdit));

        output.Should().Contain("cleanly");
        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template");
        app.Read(".template-state.json").Should().Contain("\"shell\": \"left\"");
    }

    [TestMethod]
    [DataRow("\"shell\": \"left\"", "\"shell\": \"topp\"", "*topp*shell*left, top*")]
    [DataRow("\"platforms\": \"desktop\"", "\"platforms\": \"dekstop\"", "*dekstop*platforms*android, *desktop*")]
    public void Patch_ChoiceTheTemplateDoesNotHave_StopsAndChangesNothing(string before, string after, string message)
    {
        var scenario = Regex.Match(after, "\\w+").Value + "-typo";
        var app = CreateApp($"tool-{scenario}", "--platforms", "desktop");
        var state = app.Path(".template-state.json");
        File.WriteAllText(state, File.ReadAllText(state).Replace(before, after));
        app.Read(".template-state.json").Should().Contain(after);
        Commit(app, "typo");

        var act = () => Patch(app, NextVersion(scenario, _appCodeEdit));

        act.Should().Throw<InvalidOperationException>().WithMessage(message).WithMessage("*.template-state.json*");
        TemplateFixture.Run("git", ["status", "--porcelain"], app.Root).Trim().Should().BeEmpty();
    }

    [TestMethod]
    public void Patch_AppSwitchedToAShellTheOldTemplateDidNotHave_OnlyMergesWhatChanged()
    {
        var app = CreateApp("tool-switched", "--platforms", "desktop");
        var other = CreateApp("tool-switched-other", "--platforms", "desktop", "--shell", "top");
        foreach (var file in new[] { "TopShell.xaml", "TopShell.xaml.cs" })
        {
            File.Copy(other.Path($"src/ContosoNotes/Shells/{file}"), app.Path($"src/ContosoNotes/Shells/{file}"));
        }

        UseInsteadOfLeftShell(app, "TopShell");
        var state = app.Path(".template-state.json");
        File.WriteAllText(state, File.ReadAllText(state).Replace("\"shell\": \"left\"", "\"shell\": \"top\""));
        Commit(app, "switch to the new shell");
        var old = NextVersion("switched-old", new()
        {
            [".template.config/template.json"] = text => Regex.Replace(text, @",\s*\{ ""choice"": ""top""[^}]*\}", ""),
        });

        var output = Tool(app.Root, "upgrade", "--patch", "--from-source", old, "--template-source", NextVersion("switched", _appCodeEdit));

        output.Should().NotContain("conflict");
        Skipped(output).Should().BeEquivalentTo(
            "src/ContosoNotes/Shells/LeftShell.xaml: the template removed it, and your app no longer has it there",
            "src/ContosoNotes/Shells/LeftShell.xaml.cs: the template removed it, and your app no longer has it there");
        TemplateFixture.Run("git", ["status", "--porcelain"], app.Root).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Should().OnlyContain(line => line.EndsWith("App.xaml.cs") || line.EndsWith(".template-state.json"));
        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template").And.Contain("AddScoped<IShell, TopShell>");
    }

    [TestMethod]
    public void Patch_AppHasAShellOfItsOwn_KeepsItAndMergesTheRest()
    {
        var app = CreateApp("tool-ownshell", "--platforms", "desktop");
        var own = app.Read("src/ContosoNotes/Shells/LeftShell.xaml.cs").Replace("LeftShell", "ContosoShell");
        File.WriteAllText(app.Path("src/ContosoNotes/Shells/ContosoShell.xaml.cs"), own);
        File.WriteAllText(app.Path("src/ContosoNotes/Shells/ContosoShell.xaml"), app.Read("src/ContosoNotes/Shells/LeftShell.xaml").Replace("LeftShell", "ContosoShell"));
        UseInsteadOfLeftShell(app, "ContosoShell");
        Commit(app, "a shell of our own");
        Dictionary<string, Func<string, string?>> edits = new(_appCodeEdit)
        {
            ["src/AppTemplate/Shells/LeftShell.xaml.cs"] = text => text + "\n// From the new template\n",
        };

        var output = Patch(app, NextVersion("ownshell", edits));

        app.Read("src/ContosoNotes/Shells/ContosoShell.xaml.cs").Should().Be(own);
        app.Exists("src/ContosoNotes/Shells/LeftShell.xaml.cs").Should().BeFalse("the app replaced it");
        app.Read("src/ContosoNotes/App.xaml.cs").Should().Contain("From the new template").And.Contain("AddScoped<IShell, ContosoShell>");
        output.Should().Contain("Skipped").And.Contain("LeftShell.xaml.cs", "the app may want that change in its own shell");
    }

    /// <summary>What docs/shells.md says to do once the new shell's files are there.</summary>
    private static void UseInsteadOfLeftShell(GeneratedApp app, string shell)
    {
        File.Delete(app.Path("src/ContosoNotes/Shells/LeftShell.xaml"));
        File.Delete(app.Path("src/ContosoNotes/Shells/LeftShell.xaml.cs"));

        var code = app.Path("src/ContosoNotes/App.xaml.cs");
        File.WriteAllText(code, File.ReadAllText(code).Replace("AddScoped<IShell, LeftShell>", $"AddScoped<IShell, {shell}>"));
    }

    [TestMethod]
    public void Patch_NoTemplateChange_DoesNothing()
    {
        var app = CreateApp("tool-noop", "--platforms", "desktop");

        var output = Tool(app.Root, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", TemplateFixture.PackagePath);

        output.Should().Contain("hasn't changed");
        TemplateFixture.Run("git", ["status", "--porcelain"], app.Root).Trim().Should().BeEmpty();
    }

    [TestMethod]
    public void Patch_DirtyWorkingTree_Refuses()
    {
        var app = CreateApp("tool-dirty", "--platforms", "desktop");
        File.WriteAllText(app.Path("scratch.txt"), "uncommitted");

        var act = () => Tool(app.Root, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", TemplateFixture.PackagePath);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Commit or stash*");
    }

    [TestMethod]
    public void Adopt_CreatesStateForAHandCopiedApp()
    {
        var app = CreateApp("tool-adopt", "--platforms", "windows", "--without", "share", "--shell", "top");
        File.Delete(app.Path(".template-state.json"));

        Tool(app.Root, "adopt", "--name", "ContosoNotes", "--title", "Contoso");

        using var state = JsonDocument.Parse(app.Read(".template-state.json"));
        var options = state.RootElement.GetProperty("options");
        options.GetProperty("platforms").GetString().Should().Be("windows");
        options.GetProperty("share").GetString().Should().Be("False");
        options.GetProperty("rating").GetString().Should().Be("True");
        options.GetProperty("shell").GetString().Should().Be("top");
        options.GetProperty("title").GetString().Should().Be("Contoso");
        state.RootElement.GetProperty("appliedUpgrades").GetArrayLength().Should().Be(0);
    }

    [TestMethod]
    public void Features_ListsEveryFeature()
    {
        var output = Tool(TemplateFixture.WorkRoot, "features", "--json");

        using var manifest = JsonDocument.Parse(output);
        manifest.RootElement.GetProperty("shortName").GetString().Should().Be("mzuno-app");
    }

    [TestMethod]
    public void Errors_ReadLikeMessagesNotStackTraces()
    {
        var act = () => Tool(TemplateFixture.WorkRoot, "upgrade", "--path", TemplateFixture.WorkRoot);

        act.Should().Throw<InvalidOperationException>()
            .Where(e => e.Message.Contains("mzuno-app adopt") && !e.Message.Contains("   at "));
    }

    [TestMethod]
    public void New_DryRun_PrintsTheCommandAndCreatesNothing()
    {
        var output = Tool(TemplateFixture.WorkRoot, "new", "--dry-run", "--yes", "DryRunProbe", "--without", "rating");

        output.Should().Contain("dotnet new mzuno-app -n DryRunProbe --rating false");
        Directory.Exists(Path.Combine(TemplateFixture.WorkRoot, "DryRunProbe")).Should().BeFalse();
    }

    [TestMethod]
    public void Bundled_ToolCarriesEveryNoteInTheRepository()
    {
        var app = CreateApp("tool-notes", "--platforms", "desktop");

        foreach (var note in Directory.GetFiles(Path.Combine(TemplateFixture.RepoRoot, "docs", "upgrades"), "2*.md"))
        {
            Tool(app.Root, "upgrade", "--show", Path.GetFileNameWithoutExtension(note)).Should().Contain("## Steps");
        }
    }

    [TestMethod]
    public void FreshApp_RecordsEveryPublishedNoteAsApplied()
    {
        var app = CreateApp("tool-stamped", "--platforms", "desktop");

        var state = app.Read(".template-state.json");
        foreach (var note in Directory.GetFiles(Path.Combine(TemplateFixture.RepoRoot, "docs", "upgrades"), "2*.md"))
        {
            state.Should().Contain(Path.GetFileNameWithoutExtension(note));
        }
    }
}
