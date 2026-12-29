using AwesomeAssertions;
using MZikmund.UnoApp.Cli;
using MZikmund.UnoApp.Wizard;
using Spectre.Console.Testing;

namespace Template.GenerationTests;

[TestClass]
public class InteractiveWizardTests
{
    private static TemplateManifest Manifest() => Bundled.Manifest();

    private static TestConsole NewConsole()
    {
        TestConsole console = new();
        console.Profile.Capabilities.Interactive = true;
        console.Profile.Width = 200;
        return console;
    }

    [TestMethod]
    public void Run_AcceptingEveryPrompt_KeepsDefaults()
    {
        var manifest = Manifest();
        WizardSelection selection = new(manifest);
        var console = NewConsole();
        console.Input.PushTextWithEnter("Contoso");
        foreach (var _ in manifest.Parameters)
        {
            console.Input.PushKey(ConsoleKey.Enter);
        }

        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushTextWithEnter("y");

        var confirmed = InteractiveWizard.Run(console, manifest, selection, askFeatures: true, askPlatforms: true);

        confirmed.Should().BeTrue();
        selection.Name.Should().Be("Contoso");
        selection.ToCommandLine().Should().Be("dotnet new mzuno-app -n Contoso");
    }

    [TestMethod]
    public void Run_TogglingAFeature_SwitchesItOff()
    {
        var manifest = Manifest();
        WizardSelection selection = new(manifest) { Name = "Contoso" };
        var console = NewConsole();
        foreach (var _ in manifest.Parameters)
        {
            console.Input.PushKey(ConsoleKey.Enter);
        }

        // The highlight starts on the first feature of the first group.
        console.Input.PushKey(ConsoleKey.Spacebar);
        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushTextWithEnter("y");

        InteractiveWizard.Run(console, manifest, selection, askFeatures: true, askPlatforms: false);

        selection.IsEnabled(manifest.Features.First().Id).Should().BeFalse();
    }

    [TestMethod]
    public void Run_BadNameThenGoodName_ExplainsAndRetries()
    {
        var manifest = Manifest();
        WizardSelection selection = new(manifest);
        var console = NewConsole();
        console.Input.PushTextWithEnter("1 bad name");
        console.Input.PushTextWithEnter("Contoso");
        foreach (var _ in manifest.Parameters)
        {
            console.Input.PushKey(ConsoleKey.Enter);
        }

        console.Input.PushTextWithEnter("n");

        var confirmed = InteractiveWizard.Run(console, manifest, selection, askFeatures: false, askPlatforms: false);

        confirmed.Should().BeFalse();
        selection.Name.Should().Be("Contoso");
        console.Output.Should().Contain("must start with a letter");
    }

    [TestMethod]
    public void Run_BadNamePassed_ExplainsAndAsksForAnother()
    {
        var manifest = Manifest();
        WizardSelection selection = new(manifest) { Name = "contoso.new" };
        var console = NewConsole();
        console.Input.PushTextWithEnter("Contoso");
        foreach (var _ in manifest.Parameters)
        {
            console.Input.PushKey(ConsoleKey.Enter);
        }

        console.Input.PushTextWithEnter("y");

        InteractiveWizard.Run(console, manifest, selection, askFeatures: false, askPlatforms: false).Should().BeTrue();

        selection.Validate().Should().BeEmpty();
        console.Output.Should().Contain("can't have 'new' as a part");
    }

    [TestMethod]
    public void Run_DefaultAppIdThatDoesNotWork_IsExplainedAndNotOffered()
    {
        var manifest = Manifest();
        WizardSelection selection = new(manifest) { Name = "Switch" };
        var console = NewConsole();
        foreach (var parameter in manifest.Parameters)
        {
            if (parameter.Id == "appId")
            {
                console.Input.PushTextWithEnter("com.contoso.switches");
            }
            else
            {
                console.Input.PushKey(ConsoleKey.Enter);
            }
        }

        console.Input.PushTextWithEnter("y");

        InteractiveWizard.Run(console, manifest, selection, askFeatures: false, askPlatforms: false).Should().BeTrue();

        selection.GetParameter("appId").Should().Be("com.contoso.switches");
        console.Output.Should().Contain("com.example.switch doesn't work for Android").And.NotContain("(com.example.switch)");
    }

    [TestMethod]
    public void Run_OnlyDesktopPicked_TakesAnIdThatWouldOnlyFailOnAndroid()
    {
        var manifest = Manifest();
        WizardSelection selection = new(manifest) { Name = "Switch" };
        var console = NewConsole();
        foreach (var platform in manifest.Platforms)
        {
            if (platform.Id != "desktop")
            {
                console.Input.PushKey(ConsoleKey.Spacebar);
            }

            console.Input.PushKey(ConsoleKey.DownArrow);
        }

        console.Input.PushKey(ConsoleKey.Enter);
        foreach (var _ in manifest.Parameters)
        {
            console.Input.PushKey(ConsoleKey.Enter);
        }

        console.Input.PushTextWithEnter("y");

        InteractiveWizard.Run(console, manifest, selection, askFeatures: false, askPlatforms: true).Should().BeTrue();

        selection.Platforms.Should().Equal("desktop");
        selection.Validate().Should().BeEmpty();
        console.Output.Should().NotContain("reserved word in Java");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Run_AppIdPassed_IsAskedAgainOnlyIfItDoesNotFitThePlatforms(bool android)
    {
        var manifest = Manifest();
        WizardSelection selection = new(manifest) { Name = "Contoso" };
        selection.SetPlatform("android", android);
        selection.SetParameter("appId", "com.contoso.switch");
        var console = NewConsole();
        foreach (var parameter in manifest.Parameters.Where(parameter => android || parameter.Id != "appId"))
        {
            console.Input.PushKey(ConsoleKey.Enter);
        }

        console.Input.PushTextWithEnter("y");

        InteractiveWizard.Run(console, manifest, selection, askFeatures: false, askPlatforms: false).Should().BeTrue();

        selection.Validate().Should().BeEmpty();
        selection.GetParameter("appId").Should().Be(android ? "" : "com.contoso.switch");
        console.Output.Contains("com.contoso.switch doesn't work for Android").Should().Be(android);
    }

    [TestMethod]
    public void Run_ValuesAlreadyPassed_AreNotAskedAgain()
    {
        var manifest = Manifest();
        WizardSelection selection = new(manifest) { Name = "Contoso" };
        foreach (var parameter in manifest.Parameters)
        {
            selection.SetParameter(parameter.Id, parameter.Id == "appId" ? "com.contoso.app" : parameter.Id == "githubRepo" ? "contoso/app" : parameter.Choices?[0].Id ?? "Contoso");
        }

        var console = NewConsole();
        console.Input.PushTextWithEnter("y");

        InteractiveWizard.Run(console, manifest, selection, askFeatures: false, askPlatforms: false).Should().BeTrue();

        console.Output.Should().NotContain("Display name:");
    }
}
