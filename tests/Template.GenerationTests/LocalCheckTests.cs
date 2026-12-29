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

        void Add(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(app.Path(file))!);
            File.WriteAllText(app.Path(file), text);
        }

        // As apps grow: a test project that isn't in the solution, and a library that only helps the tests.
        Add("tests/Contoso.More.Tests/Contoso.More.Tests.csproj", """
            <Project Sdk="MSTest.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>
            """);
        Add("tests/Contoso.More.Tests/MoreTests.cs", """
            using Microsoft.VisualStudio.TestTools.UnitTesting;

            [TestClass]
            public class MoreTests
            {
                [TestMethod]
                public void More_Passes() => Assert.IsNotNull(this);
            }
            """);
        Add("tests/Contoso.TestHelpers/Contoso.TestHelpers.csproj", """
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>
            """);

        check().Should().Contain("Test Contoso.More.Tests ... ok").And.Contain("Test Contoso.TestHelpers ... not a test project")
            .And.Contain("All quick checks passed");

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
