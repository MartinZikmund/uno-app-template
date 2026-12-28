using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class LocalCheckTests
{
    [TestMethod]
    public void Default_KnowsNothingOfTheTemplatesOwnTests()
    {
        var app = TemplateFixture.Generate("check-default", "App1");

        app.Read("build/check.ps1").Should().Contain("src/App1/App1.csproj").And.NotContain("Template").And.NotContain("#if");
    }
}

/// <summary>Runs the real check in a real app, and breaks one thing at a time.</summary>
[TestClass]
[TestCategory("Build")]
[DoNotParallelize]
public class LocalCheckBuildTests
{
    [TestCleanup]
    public void DeleteBuildOutput() => TemplateFixture.DeleteBuildOutput(TemplateFixture.WorkRoot);

    [TestMethod]
    public void NewApp_PassesUntilSomethingBreaks()
    {
        var app = TemplateFixture.Generate("b-check", "Contoso", "--platforms", "desktop");
        var check = () => TemplateFixture.Run("pwsh", ["-NoProfile", "build/check.ps1"], app.Root);

        check().Should().Contain("All quick checks passed");

        var xaml = app.Path("src/Contoso/App.xaml");
        var badlyFormatted = File.ReadAllText(xaml).Replace("<Application.Resources>", "<Application.Resources   >");
        File.WriteAllText(xaml, badlyFormatted);
        File.WriteAllText(app.Path("tests/Contoso.Core.Tests/BrokenTests.cs"), """
            namespace Contoso.Core.Tests;

            [TestClass]
            public class BrokenTests
            {
                [TestMethod]
                public void Broken_Fails() => Assert.Fail();
            }
            """);
        File.WriteAllText(app.Path("src/Contoso/Broken.cs"), "namespace Contoso; public class Broken { public int Number => \"text\"; }");

        check.Should().Throw<InvalidOperationException>()
            .WithMessage("*exited with 1:*FAIL: *App.xaml*failed Broken_Fails*error CS0029*FAILED in * s: XAML formatting, Test Contoso.Core.Tests, Build net11.0-desktop*");
        File.ReadAllText(xaml).Should().Be(badlyFormatted, "it only fixes when asked");
    }
}
