using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class OutputTests
{
    private static readonly string[] _leakedTokens =
    [
        "AppTemplate", "apptemplate", "App Template", "AppTmpl", "Martin Zikmund", "mzikmund",
        "__opt_", "__TEMPLATE_VERSION__", "__APPLIED_UPGRADES__",
        "Template.SelfTests", "template-selftest", "verify-dev-assets", "verify-worktree", "superpowers/",
    ];

    private static readonly Regex _marker = new(@"(//|<!--\s*|^\s*)#(if \(|else\b|endif\b)", RegexOptions.Multiline);

    [TestMethod]
    public void DeleteBuildOutput_RemovesOnlyBinAndObj()
    {
        var root = Directory.CreateDirectory(Path.Combine(TemplateFixture.WorkRoot, "delete-build-output")).FullName;
        foreach (var folder in new[] { "src/App/bin/Debug/bin", "src/App/obj", "tests/App.Tests/bin", "src/App/binaries" })
        {
            Directory.CreateDirectory(Path.Combine(root, folder));
            File.WriteAllText(Path.Combine(root, folder, "file.txt"), "");
        }

        TemplateFixture.DeleteBuildOutput(root);

        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Should().Equal("src/App/binaries/file.txt");
    }

    [TestMethod]
    public void Default_ContainsEveryPlatformAndFeature()
    {
        var app = TemplateFixture.Generate("default-output", "ContosoNotes");

        app.Exists("src/ContosoNotes.slnx").Should().BeTrue();
        app.Exists("src/ContosoNotes/ContosoNotes.csproj").Should().BeTrue();
        app.Exists("src/ContosoNotes.Core/ContosoNotes.Core.csproj").Should().BeTrue();
        app.Exists("tests/ContosoNotes.Core.Tests/ContosoNotes.Core.Tests.csproj").Should().BeTrue();
        app.Exists("src/ContosoNotes.Core/Services/Rating/AppRatingService.cs").Should().BeTrue();
        app.Exists("src/ContosoNotes/Platforms/Android/AndroidManifest.xml").Should().BeTrue();
        app.Exists("src/WorktreeIdentity.props").Should().BeTrue();
        app.Exists("AGENTS.md").Should().BeTrue();
        app.Exists(".specify").Should().BeTrue();
        app.Read("src/ContosoNotes/ContosoNotes.csproj").Should().Contain("net11.0-android").And.Contain("net11.0-browserwasm");
    }

    [TestMethod]
    public void Default_LeavesNoTemplateInternalsBehind()
    {
        var app = TemplateFixture.Generate("default-internals", "ContosoNotes");

        foreach (var path in new[]
        {
            ".template.config", "template", "tools", "scripts", "docs/superpowers", "docs/upgrades", "tests/Template.SelfTests",
            "tests/Template.GenerationTests", ".github/workflows/template-selftest.yml", ".github/workflows/template-wizard-preview.yml", ".github/FUNDING.yml",
            "docs/versioning-migration.md", ".claude/rules/template-upgrades.md", "LICENSE",
        })
        {
            app.Exists(path).Should().BeFalse($"{path} belongs to the template, not to an app");
        }

        app.Exists("docs/TEMPLATE-LICENSE.txt").Should().BeTrue();
        app.Read("docs/TEMPLATE-LICENSE.txt").Should().Contain("Martin Zikmund", "the MIT notice must survive");
    }

    [TestMethod]
    public void Default_LeaksNoTemplateIdentity()
    {
        var app = TemplateFixture.Generate("default-leaks", "ContosoNotes");

        List<string> leaks = [];
        foreach (var file in app.TextFiles())
        {
            if (file == "docs/TEMPLATE-LICENSE.txt")
            {
                continue;
            }

            var text = app.Read(file);
            leaks.AddRange(_leakedTokens.Where(text.Contains).Select(token => $"{file}: {token}"));
        }

        leaks.Should().BeEmpty();
    }

    [TestMethod]
    public void Default_KeepsTheToolPackageNameInUpgradeDocs()
    {
        var app = TemplateFixture.Generate("default-pkgname", "ContosoNotes");

        // sourceName must not rewrite references back to the template's own packages.
        app.Read("docs/template-upgrades.md").Should().Contain("MZikmund.UnoApp.Cli");
        app.Read(".template-state.json").Should().Contain("MZikmund.UnoApp.Templates");
    }

    [TestMethod]
    public void Pack_ContainsEveryTrackedTemplateFile()
    {
        var app = TemplateFixture.Generate("default-complete", "ContosoNotes");

        // Extensionless files are the known casualty: NuGet reads such a PackagePath as a folder and nests the file.
        app.AllFiles().Should().NotContain(f => Regex.IsMatch(f, @"(?:^|/)([^/.]+)/(?:.*/)?\1$"));
        File.Exists(app.Path("src/ContosoNotes/Platforms/WebAssembly/wwwroot/_headers")).Should().BeTrue();
        app.Exists(".specify/extensions/.registry").Should().BeTrue();
        app.Exists(".gitignore").Should().BeTrue();
        app.Exists(".editorconfig").Should().BeTrue();
        app.Exists(".config/dotnet-tools.json").Should().BeTrue();
    }

    [TestMethod]
    public void Default_LeavesNoConditionalMarkers()
    {
        var app = TemplateFixture.Generate("default-markers", "ContosoNotes");

        var offenders = app.TextFiles()
            .Where(f => Path.GetExtension(f) is not ".cs")
            .Where(f => _marker.IsMatch(app.Read(f)))
            .ToList();
        var csOffenders = app.AllFiles()
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal))
            .Where(f => app.Read(f).Contains("//#", StringComparison.Ordinal))
            .ToList();

        offenders.Should().BeEmpty();
        csOffenders.Should().BeEmpty();
    }

    [TestMethod]
    public void Default_MapsTheToolkitUnoPackagesToTheirFeed()
    {
        // The CommunityToolkit.Uno.* packages aren't on nuget.org yet, so an app can't restore without this.
        var app = TemplateFixture.Generate("default-nugetconfig", "App1");

        app.Exists("nuget.config").Should().BeTrue();
        var config = XDocument.Parse(app.Read("nuget.config"));
        var mappings = config.Descendants("packageSource")
            .ToDictionary(s => (string)s.Attribute("key")!, s => s.Elements("package").Select(p => (string)p.Attribute("pattern")!).ToArray());
        mappings["nuget.org"].Should().Equal("*");
        mappings["CommunityToolkit-MainLatest"].Should().Equal("CommunityToolkit.Uno.*");
    }

    [TestMethod]
    public void Default_KeepsRealPreprocessorDirectives()
    {
        var app = TemplateFixture.Generate("default-directives", "ContosoNotes");

        var appCode = app.Read("src/ContosoNotes/App.xaml.cs");
        appCode.Should().Contain("#if DEBUG").And.Contain("UseEnvironment(Environments.Development)");
        app.Read("src/ContosoNotes/Services/ShareService.cs").Should().Contain("#if !HAS_UNO");
        app.Read("src/ContosoNotes/Infrastructure/AppEnvironment.cs").Should().Contain("#if APP_CHANNEL_DEV && APP_CI_BUILD");
    }

    [TestMethod]
    public void Options_ApplyIdentity()
    {
        var app = TemplateFixture.Generate(
            "identity", "ContosoNotes", "--title", "Contoso Notes", "--app-id", "com.contoso.notes", "--publisher", "Contoso Ltd", "--github-repo", "contoso/notes");

        var csproj = app.Read("src/ContosoNotes/ContosoNotes.csproj");
        csproj.Should().Contain("<ApplicationTitle>Contoso Notes</ApplicationTitle>")
            .And.Contain("<ApplicationTitle>Contoso Notes Dev</ApplicationTitle>")
            .And.Contain("<ApplicationId>com.contoso.notes</ApplicationId>")
            .And.Contain("<ApplicationId>com.contoso.notes.dev</ApplicationId>")
            .And.Contain("<ApplicationPublisher>Contoso Ltd</ApplicationPublisher>");
        app.Read(".github/ISSUE_TEMPLATE/config.yml").Should().Contain("contoso/notes/discussions");
        app.Read(".template-state.json").Should().Contain("MartinZikmund/uno-app-template/tree/main/docs/upgrades", "upgrade notes stay in the template's repo");
        app.Read("docs/release-pipeline.md").Should().Contain("com.contoso.notes");
    }

    [TestMethod]
    public void Options_DefaultIdentityDerivesFromName()
    {
        var app = TemplateFixture.Generate("identity-default", "Contoso.Notes2");

        var csproj = app.Read("src/Contoso.Notes2/Contoso.Notes2.csproj");
        csproj.Should().Contain("<ApplicationId>com.example.contosonotes2</ApplicationId>")
            .And.Contain("<ApplicationTitle>Contoso.Notes2</ApplicationTitle>");
        app.Read("src/MobileLabels.targets").Should().Contain(">Contoso<", "the iOS short name is the first seven characters");
        app.Read("src/Contoso.Notes2/App.xaml.cs").Should().Contain("\"Contoso.Notes2.db\"", "web apps on one domain share their files");
    }

    [TestMethod]
    public void StateFile_RecordsChoices()
    {
        var app = TemplateFixture.Generate("state", "ContosoNotes", "--platforms", "windows", "--platforms", "wasm", "--rating", "false");

        using var state = JsonDocument.Parse(app.Read(".template-state.json"));
        var root = state.RootElement;
        root.GetProperty("name").GetString().Should().Be("ContosoNotes");
        root.GetProperty("templateVersion").GetString().Should().MatchRegex(@"^\d+\.\d+");
        var options = root.GetProperty("options");
        options.GetProperty("rating").GetString().Should().BeEquivalentTo("false");
        options.GetProperty("share").GetString().Should().BeEquivalentTo("true");
        options.GetProperty("platforms").GetString()!.Split('|').Should().BeEquivalentTo("windows", "wasm");
        root.GetProperty("appliedUpgrades").EnumerateArray().Select(e => e.GetString()).Should().NotContain("__APPLIED_UPGRADES__");
        options.GetProperty("title").GetString().Should().Be("ContosoNotes");
        options.GetProperty("appId").GetString().Should().Be("com.example.contosonotes");
        options.GetProperty("publisher").GetString().Should().Be("Your Name");
        options.GetProperty("githubRepo").GetString().Should().Be("your-org/your-repo");
    }

    [TestMethod]
    public void GithubRepo_FillsTheRepositoryUrlSetting()
    {
        var app = TemplateFixture.Generate("repo-url", "ContosoNotes", "--github-repo", "contoso/notes");

        var settings = app.Read("src/ContosoNotes/appsettings.json");
        settings.Should().Contain("\"RepositoryUrl\": \"https://github.com/contoso/notes\"");
        settings.Should().NotContain("uno-app-template");
    }

    [TestMethod]
    [DataRow("http", "src/App1/Services/Http/DebugHttpHandler.cs", "UseHttp", "src/App1/App.xaml.cs")]
    [DataRow("sqlite", null, "sqlite-net-e", "src/Directory.Packages.props")]
    [DataRow("secret-store", "src/App1.Core/Services/Secrets/ISecretStore.cs", "SecretStore", "src/App1/App.xaml.cs")]
    [DataRow("dialogs", null, null, null)]
    [DataRow("launcher", null, null, null)]
    [DataRow("rating", "src/App1.Core/Services/Rating/AppRatingService.cs", "OfferUserRating", "src/App1/Services/Settings/AppPreferences.cs")]
    [DataRow("share", "src/App1/Services/ShareService.cs", "IShareService", "src/App1/App.xaml.cs")]
    [DataRow("file-picker", "src/App1.Core/Services/FilePickerService.cs", "IFilePickerService", "src/App1/App.xaml.cs")]
    [DataRow("display-request", "src/App1.Core/Services/DisplayRequestManager.cs", "IDisplayRequestManager", "src/App1/App.xaml.cs")]
    [DataRow("file-logging", "src/App1/Services/FolderLauncher.cs", "Serilog", "src/App1/App.xaml.cs")]
    [DataRow("czech", "src/App1/Strings/cs/Resources.resw", "\"cs\"", "src/App1/appsettings.json")]
    [DataRow("language-picker", "src/App1/App.Language.cs", "ApplyChosenLanguage", "src/App1/App.xaml.cs")]
    [DataRow("dev-assets", "src/DevAssets.targets", "DevAssets.targets", "src/Directory.Build.targets")]
    [DataRow("worktree-identity", "src/WorktreeIdentity.targets", "WorktreeName", "src/App1/WindowShell.xaml.cs")]
    [DataRow("xaml-styler", "Settings.XamlStyler", null, null)]
    [DataRow("tests", "tests/App1.Core.Tests/App1.Core.Tests.csproj", "Core.Tests", "src/App1.slnx")]
    [DataRow("ci", ".github/workflows/ci.yml", null, null)]
    [DataRow("packaging", ".github/workflows/release.yml", null, null)]
    [DataRow("mac-app-store", "src/App1/Platforms/Desktop/macOS/Entitlements.plist", "build-macos", ".github/workflows/release.yml")]
    [DataRow("agents", null, null, null)]
    [DataRow("spec-kit", ".specify/memory/constitution.md", null, null)]
    [DataRow("community", ".github/PULL_REQUEST_TEMPLATE.md", null, null)]
    public void FeatureOff_RemovesItsTraces(string option, string? removedFile, string? removedText, string? textFile)
    {
        var app = TemplateFixture.Generate($"off-{option}", "App1", $"--{option}", "false");

        if (removedFile is not null)
        {
            app.Exists(removedFile).Should().BeFalse();
        }

        if (removedText is not null)
        {
            app.Read(textFile!).Should().NotContain(removedText);
        }
    }

    [TestMethod]
    public void SqliteOff_RemovesTheStorage()
    {
        var app = TemplateFixture.Generate("no-storage", "App1", "--sqlite", "false");

        app.Exists("src/App1.Core/Services/Data").Should().BeFalse();
        app.Exists("tests/App1.Core.Tests/Services/Data").Should().BeFalse();
        app.Exists("docs/sqlite-storage.md").Should().BeFalse();
        app.Read("docs/README.md").Should().NotContain("sqlite-storage.md");
        app.Read("src/App1/App.xaml.cs").Should().NotContain("Services.Data").And.NotContain("IDataService").And.NotContain("IBackupService");
    }

    [TestMethod]
    public void SqliteOn_AddsTheStorageAndKeepsItOutOfTvos()
    {
        var app = TemplateFixture.Generate("storage", "App1", "--platforms", "tvos", "--platforms", "desktop");

        app.Exists("src/App1.Core/Services/Data/SqliteDataService.cs").Should().BeTrue();
        app.Exists("tests/App1.Core.Tests/Services/Data/SqliteDataServiceTests.cs").Should().BeTrue();
        app.Read("docs/README.md").Should().Contain("sqlite-storage.md");
        app.Read("src/App1.Core/App1.Core.csproj").Should().Contain("<Compile Remove=\"Services/Data/**\" />");
        app.Read("src/App1/App.xaml.cs").Should().MatchRegex(@"#if !__TVOS__\s+services\.AddSingleton<IDataService>");
    }

    [TestMethod]
    public void SqliteWithoutTests_LeavesNoStorageTests()
    {
        var app = TemplateFixture.Generate("storage-no-tests", "App1", "--tests", "false");

        app.Exists("src/App1.Core/Services/Data/SqliteDataService.cs").Should().BeTrue();
        app.Exists("tests").Should().BeFalse();
    }

    [TestMethod]
    public void FileLoggingOff_LeavesNothingInSharedFiles()
    {
        var app = TemplateFixture.Generate("file-logging-leftovers", "App1", "--file-logging", "false");

        app.Read("src/Directory.Build.props").Should().NotContain("LoggingSerilog");
        app.Read("src/App1/App.xaml.cs").Should().NotContain("StartFileLogging").And.NotContain("LogFolder");
        app.Read("src/App1/App.StartupFailure.cs").Should().NotContain("Log.").And.NotContain("_logFolder").And.NotContain("_bootstrapLogger");
        app.Read("src/App1/Views/SettingsView.xaml").Should().NotContain("OpenLogsFolder");
        app.Read("src/App1.Core/ViewModels/SettingsViewModel.cs").Should().NotContain("LogsFolder");
        foreach (var language in new[] { "en", "cs" })
        {
            app.Read($"src/App1/Strings/{language}/Resources.resw").Should()
                .NotContain("OpenLogsFolder").And.NotContain("ErrorDialog").And.NotContain("name=\"Close\"");
        }

        app.Exists("src/App1/App.Logging.cs").Should().BeFalse();
        app.Exists("src/App1.Core/Services/Logging").Should().BeFalse();
        app.Exists("docs/logging.md").Should().BeFalse();
        app.Read("docs/README.md").Should().NotContain("logging.md");
    }

    [TestMethod]
    public void FileLoggingOn_KeepsDialogsEvenWhenTurnedOff()
    {
        var app = TemplateFixture.Generate("file-logging-deps", "App1", "--dialogs", "false");

        app.Exists("src/App1/Services/Dialogs/DialogService.cs").Should().BeTrue();
        app.Exists("src/App1/Services/Dialogs/ErrorDialogService.cs").Should().BeTrue();
    }

    [TestMethod]
    public void DisplayRequestOff_DropsItsPagesAndPlatformFiles()
    {
        var app = TemplateFixture.Generate("display-request-files", "App1", "--display-request", "false");

        app.AllFiles().Select(Path.GetFileNameWithoutExtension).Should().NotContain(
            ["IDisplayRequestManager", "DisplayRequestManagerTests", "IDisplayWakeLock", "DisplayWakeLock", "keep-screen-on", "serial-disposable"]);
        app.Read("docs/README.md").Should().NotContain("serial-disposable").And.NotContain("keep-screen-on");
    }

    [TestMethod]
    public void CzechOff_RemovesItFromTheIosLocalizationList()
    {
        var app = TemplateFixture.Generate("czech-plist", "App1", "--czech", "false");

        var plist = app.Read("src/App1/Platforms/iOS/Info.plist");
        plist.Should().Contain("<string>en</string>").And.NotContain("<string>cs</string>").And.NotContain("#if");

        var tvPlist = app.Read("src/App1/Platforms/tvOS/Info.plist");
        tvPlist.Should().Contain("<string>en</string>").And.NotContain("<string>cs</string>").And.NotContain("#if");
        app.Exists("src/App1/Platforms/tvOS/Resources/cs.lproj").Should().BeFalse();
    }

    [TestMethod]
    public void HttpOff_DropsTheLogFormatterAndItsTests()
    {
        var app = TemplateFixture.Generate("http-formatter", "App1", "--http", "false");

        app.Exists("src/App1.Core/Services/Http").Should().BeFalse();
        app.Exists("tests/App1.Core.Tests/Services/Http").Should().BeFalse();
    }

    [TestMethod]
    public void IdeFiles_ListOnlyThePlatformsTheAppHas()
    {
        var app = TemplateFixture.Generate("ide-files", "App1", "--platforms", "windows");

        app.Read("src/.vscode/launch.json").Should().NotContain("net11.0-desktop").And.NotContain("browserwasm").And.NotContain("android");
        app.Read("src/.vscode/tasks.json").Should().NotContain("build-wasm").And.NotContain("build-desktop");
        app.Read("src/.run/App1.run.xml").Should().Contain("WinAppSDK").And.NotContain("Desktop").And.NotContain("WebAssembly");
    }

    [TestMethod]
    public void FileLoggingOff_DropsDialogsWhenTurnedOff()
    {
        var app = TemplateFixture.Generate("file-logging-nodeps", "App1", "--dialogs", "false", "--launcher", "false", "--file-logging", "false");

        app.Exists("src/App1/Services/Dialogs").Should().BeFalse();
        app.Exists("src/App1.Core/Services/Dialogs").Should().BeFalse();
        app.Exists("tests/App1.Core.Tests/Services/Dialogs").Should().BeFalse();
        app.Exists("src/App1/Services/LauncherService.cs").Should().BeFalse();
        app.Read("src/App1/Strings/en/Resources.resw").Should().NotContain("name=\"Cancel\"");
    }

    [TestMethod]
    public void SpecKitOn_KeepsAgentsEvenWhenTurnedOff()
    {
        var app = TemplateFixture.Generate("spec-deps", "App1", "--agents", "false");

        app.Exists("AGENTS.md").Should().BeTrue();
        app.Exists(".claude/skills/speckit-plan/SKILL.md").Should().BeTrue();
    }

    [TestMethod]
    public void AgentsAndSpecKitOff_RemovesAllAgentFiles()
    {
        var app = TemplateFixture.Generate("no-agents", "App1", "--agents", "false", "--spec-kit", "false");

        app.Exists("AGENTS.md").Should().BeFalse();
        app.Exists("CLAUDE.md").Should().BeFalse();
        app.Exists(".claude").Should().BeFalse();
        app.Read("src/App1.slnx").Should().NotContain("CLAUDE.md");
    }

    [TestMethod]
    [DataRow("android", "Platforms/Android", "net11.0-android", ".github/workflows/_build-android.yml")]
    [DataRow("ios", "Platforms/iOS", "net11.0-ios", ".github/workflows/_build-ios.yml")]
    [DataRow("tvos", "Platforms/tvOS", "net11.0-tvos", ".github/workflows/_build-tvos.yml")]
    [DataRow("windows", "Platforms/Windows", "net11.0-windows", ".github/workflows/_build-windows.yml")]
    [DataRow("desktop", "Platforms/Desktop", "net11.0-desktop", ".github/workflows/_build-desktop.yml")]
    [DataRow("wasm", "Platforms/WebAssembly", "net11.0-browserwasm", ".github/workflows/_build-wasm.yml")]
    public void PlatformOff_RemovesItsHead(string platform, string folder, string tfm, string? workflow)
    {
        string[] all = ["android", "ios", "tvos", "windows", "desktop", "wasm"];
        var options = all.Where(p => p != platform).SelectMany(p => new[] { "--platforms", p }).ToArray();

        var app = TemplateFixture.Generate($"no-{platform}", "App1", options);

        app.Exists($"src/App1/{folder}").Should().BeFalse();
        app.Read("src/App1/App1.csproj").Should().NotContain(tfm);
        app.Read("src/App1.Core/App1.Core.csproj").Should().NotContain(tfm);
        if (workflow is not null)
        {
            app.Exists(workflow).Should().BeFalse();
        }

        foreach (var other in all.Where(p => p != platform))
        {
            app.Read("src/App1/App1.csproj").Should().Contain(other switch
            {
                "android" => "net11.0-android",
                "ios" => "net11.0-ios",
                "tvos" => "net11.0-tvos",
                "windows" => "net11.0-windows",
                "desktop" => "net11.0-desktop",
                _ => "net11.0-browserwasm",
            });
        }
    }

    [TestMethod]
    public void MacAppStoreWithoutIos_KeepsTheAppStoreConnectTooling()
    {
        var app = TemplateFixture.Generate("mac-no-ios", "App1", "--platforms", "desktop");

        app.Exists("build/macos/package-app-store.sh").Should().BeTrue();
        app.Read(".github/workflows/_build-macos.yml").Should().Contain("build/macos/check-launch.sh");
        app.Read("build/macos/check-launch.sh").Should().Contain("src/App1/Platforms/Desktop/macOS/Entitlements.plist");
        app.Exists("build/macos/starter.m").Should().BeTrue("the packaging script compiles it");
        app.Exists(".github/scripts/asc_op.py").Should().BeTrue("the macOS review submission runs it");
        app.Exists(".github/scripts/test_asc_op.py").Should().BeTrue();
        app.Read(".github/workflows/release.yml").Should().Contain("submit-mac-appstore").And.NotContain("submit-appstore:");
        app.Read(".github/workflows/store-ops.yml").Should().Contain("- macappstore-pause").And.NotContain("- appstore-pause");
        app.Read("src/App1/App1.csproj").Should().Contain("UnoMacOSCustomInfoPlist");
    }

    [TestMethod]
    [DataRow("android", false)]
    [DataRow("windows", true)]
    [DataRow("desktop", true)]
    public void WindowSize_OnlyInAppsWithADesktopWindow(string platform, bool expected)
    {
        var app = TemplateFixture.Generate($"window-{platform}", "App1", "--platforms", platform);

        app.Exists("src/App1.Core/Infrastructure/WindowSizing.cs").Should().Be(expected);
        app.Exists("src/App1/Infrastructure/DesktopWindowSize.cs").Should().Be(expected);
        app.Exists("tests/App1.Core.Tests/Infrastructure/WindowSizingTests.cs").Should().Be(expected);
        app.Exists("docs/window.md").Should().Be(expected);
        app.Read("docs/README.md").Contains("window.md").Should().Be(expected);
    }

    [TestMethod]
    public void DesktopOff_DropsTheMacAppStore()
    {
        var app = TemplateFixture.Generate("mac-no-desktop", "App1", "--platforms", "windows");

        app.Exists("src/App1/Platforms/Desktop").Should().BeFalse();
        app.Exists("src/App1.Core/Infrastructure/MacAppearance.cs").Should().BeFalse();
        app.Exists("build/macos").Should().BeFalse();
        app.Exists(".github/workflows/_build-macos.yml").Should().BeFalse();
        app.Exists(".github/scripts/asc_op.py").Should().BeFalse();
        app.Exists(".github/scripts/test_asc_op.py").Should().BeFalse("it tests a script the app doesn't have");
        app.Exists("tests/App1.Core.Tests/Infrastructure/MacAppearanceTests.cs").Should().BeFalse();
        app.Exists("docs/mac-app-store.md").Should().BeFalse();
        app.Read(".github/workflows/release.yml").Should().NotContain("macos").And.NotContain("#if");
        app.Read("src/App1/App1.csproj").Should().NotContain("UnoMacOS");
        app.Read("src/Directory.Build.targets").Should().NotContain("SetMacOSBundleVersion");
        app.Read("src/App1/Services/Theming/ThemeManager.cs").Should().NotContain("MacAppearance");
    }

    [TestMethod]
    public void TvosOff_RemovesItsSetup()
    {
        var app = TemplateFixture.Generate("no-tvos-setup", "App1", "--platforms", "desktop");

        var project = app.Read("src/App1/App1.csproj");
        project.Should().NotContain("docs/tvos.md");
        app.Read("src/App1.Core/App1.Core.csproj").Should().NotContain("docs/tvos.md").And.NotContain("IsTvOS)' == 'true'");
        app.Exists("docs/tvos.md").Should().BeFalse();
        app.Read(".github/workflows/ci.yml").Should().NotContain("net11.0-tvos");
    }

    [TestMethod]
    [DataRow("iOS")]
    [DataRow("tvOS")]
    public void AppleHeads_MigrateSettingsBeforeTheAppStarts(string platform)
    {
        var app = TemplateFixture.Generate($"settings-{platform}", "App1", "--platforms", platform.ToLowerInvariant());

        // Creating App already reads a saved setting, so the move has to come before the host.
        app.Read($"src/App1/Platforms/{platform}/Main.{platform}.cs").Should().MatchRegex(
            @"(?s)ApplicationDataMigrator\.MigrateSettings\(\).*catch \(IOException\).*UnoPlatformHostBuilder\.Create\(\)");
    }

    [TestMethod]
    [DataRow("ios", true)]
    [DataRow("desktop", false)]
    public void PrBuildMatrix_CompilesIosOnlyWhenTheAppHasIt(string platforms, bool expected)
    {
        var app = TemplateFixture.Generate($"pr-matrix-{platforms}", "App1", "--platforms", platforms);

        var ci = app.Read(".github/workflows/ci.yml");

        ci.Contains("tfm: net11.0-ios").Should().Be(expected);
        ci.Contains("  build:").Should().BeTrue();
    }

    [TestMethod]
    public void TvosOn_DropsDocsForWhatTheAppLeftOut()
    {
        var bare = TemplateFixture.Generate("tvos-bare-docs", "App1", "--platforms", "tvos", "--sqlite", "false", "--share", "false", "--rating", "false", "--launcher", "false", "--ci", "false", "--packaging", "false");
        var full = TemplateFixture.Generate("tvos-full-docs", "App1", "--platforms", "tvos");

        var docs = bare.Read("docs/tvos.md");
        docs.Should().NotContain("SourceGear").And.NotContain("share sheet").And.NotContain("LauncherService").And.NotContain("## CI");
        full.Read("docs/tvos.md").Should().Contain("SourceGear").And.Contain("share sheet").And.Contain("LauncherService").And.Contain("## CI");
        full.Read("src/App1/App1.csproj").Should().Contain("docs/tvos.md");
    }

    [TestMethod]
    public void WindowsOff_RemovesItsPackageSizeSetup()
    {
        var app = TemplateFixture.Generate("no-win-size", "App1", "--platforms", "desktop", "--platforms", "wasm");

        app.Exists("src/App1/TrimmerRoots.xml").Should().BeFalse();
        var project = app.Read("src/App1/App1.csproj");
        project.Should().NotContain("TrimmerRootDescriptor");
        project.Should().NotContain("PrunePackageReference");
        project.Should().NotContain("WindowsAppSDKSelfContained");
    }

    [TestMethod]
    public void WindowsOn_KeepsItsPackageSizeSetup()
    {
        var app = TemplateFixture.Generate("win-size", "App1", "--platforms", "windows");

        app.Exists("src/App1/TrimmerRoots.xml").Should().BeTrue();
        var project = app.Read("src/App1/App1.csproj");
        project.Should().Contain("TrimmerRootDescriptor");
        project.Should().Contain("PrunePackageReference");
        project.Should().Contain("WindowsAppSDKSelfContained");
    }

    [TestMethod]
    [DataRow("all", new[] { "android", "ios", "tvos", "windows", "desktop", "wasm" })]
    [DataRow("nowasm", new[] { "windows", "desktop" })]
    [DataRow("nodesktop", new[] { "wasm", "windows" })]
    [DataRow("wasmdesktop", new[] { "wasm", "desktop" })]
    [DataRow("onlywasm", new[] { "wasm" })]
    [DataRow("onlywin", new[] { "windows" })]
    [DataRow("onlydesktop", new[] { "desktop" })]
    [DataRow("mobile", new[] { "android", "ios" })]
    public void LaunchSettings_StayValidJson(string scenario, string[] platforms)
    {
        var options = platforms.SelectMany(p => new[] { "--platforms", p }).ToArray();

        var app = TemplateFixture.Generate($"launch-{scenario}", "App1", options);

        JsonDocumentOptions strict = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = false };
        var parse = () => JsonDocument.Parse(app.Read("src/App1/Properties/launchSettings.json"), strict).Dispose();
        parse.Should().NotThrow();
    }

    [TestMethod]
    [DataRow("windows", true)]
    [DataRow("desktop", false)]
    public void TrimSafetySetup_FollowsTheWindowsHead(string platform, bool expected)
    {
        var app = TemplateFixture.Generate($"trim-safety-{platform}", "App1", "--platforms", platform);

        app.Read("src/App1/App1.csproj").Contains("<AllowUnsafeBlocks>true</AllowUnsafeBlocks>").Should().Be(expected);
        app.Read("src/Directory.Build.targets").Contains("CsWinRT1028").Should().Be(expected);
        if (expected)
        {
            // ObservableCollection lists crash the trimmed app without this root.
            app.Read("src/App1/TrimmerRoots.xml").Should().Contain("INotifyCollectionChanged/Vftbl");
        }
    }

    [TestMethod]
    public void WebManifest_OpensTheAppAtTheRootAndInASubfolder()
    {
        var app = TemplateFixture.Generate("web-manifest", "App1", "--platforms", "wasm");
        using var manifest = JsonDocument.Parse(app.Read("src/App1/Platforms/WebAssembly/manifest.webmanifest"));
        var startUrl = manifest.RootElement.GetProperty("start_url").GetString()!;
        var scope = manifest.RootElement.GetProperty("scope").GetString()!;

        foreach (var site in new[] { "https://example.com/", "https://example.com/some-folder/" })
        {
            Uri manifestUrl = new($"{site}manifest.webmanifest");
            new Uri(manifestUrl, startUrl).AbsoluteUri.Should().Be($"{site}index.html", "browsers know an installed app by this address, so an update with another one becomes a second app");
            new Uri(manifestUrl, scope).AbsoluteUri.Should().Be(site);
        }

        manifest.RootElement.TryGetProperty("id", out _).Should().BeFalse("it ignores the folder, so apps in different folders of one domain would count as the same app");
    }

    [TestMethod]
    [DataRow("default", new string[0])]
    [DataRow("off", new[] { "--agents", "false", "--spec-kit", "false", "--worktree-identity", "false", "--dev-assets", "false", "--file-logging", "false", "--xaml-styler", "false", "--tests", "false", "--ci", "false", "--packaging", "false", "--community", "false" })]
    [DataRow("windows", new[] { "--platforms", "windows" })]
    [DataRow("wasm", new[] { "--platforms", "wasm" })]
    [DataRow("desktop", new[] { "--platforms", "desktop" })]
    [DataRow("android", new[] { "--platforms", "android" })]
    [DataRow("tvos", new[] { "--platforms", "tvos" })]
    [DataRow("tvos-bare", new[] { "--platforms", "tvos", "--worktree-identity", "false", "--dev-assets", "false", "--ci", "false", "--packaging", "false" })]
    [DataRow("nopackaging", new[] { "--packaging", "false" })]
    [DataRow("noci", new[] { "--ci", "false" })]
    [DataRow("nosqlite", new[] { "--sqlite", "false" })]
    [DataRow("notests", new[] { "--tests", "false" })]
    public void MarkdownLinks_ResolveInsideTheApp(string scenario, string[] options)
    {
        var app = TemplateFixture.Generate($"links-{scenario}", "App1", options);
        Regex link = new(@"\]\((?!https?:|#|mailto:)([^)#\s]+)");

        List<string> broken = [];
        foreach (var file in app.AllFiles().Where(f => f.EndsWith(".md", StringComparison.Ordinal) && !IsVendored(f)))
        {
            var directory = Path.GetDirectoryName(app.Path(file))!;
            foreach (Match match in link.Matches(app.Read(file)))
            {
                var target = match.Groups[1].Value;
                if (!File.Exists(Path.Combine(directory, target)) && !Directory.Exists(Path.Combine(directory, target)))
                {
                    broken.Add($"{file} -> {target}");
                }
            }
        }

        broken.Should().BeEmpty();
    }

    private static bool IsVendored(string file) => file.StartsWith(".specify/", StringComparison.Ordinal) || file.Contains("/speckit-", StringComparison.Ordinal);
}
