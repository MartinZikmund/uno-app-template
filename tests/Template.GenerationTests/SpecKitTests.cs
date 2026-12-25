using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class SpecKitTests
{
    [TestMethod]
    [DataRow("on", "true")]
    [DataRow("off", "false")]
    public void ClaudeMd_DoesNotPointAtAPlanTheAppDoesNotHave(string scenario, string specKit)
    {
        var app = TemplateFixture.Generate($"claude-md-{scenario}", "App1", "--spec-kit", specKit);

        app.Read("CLAUDE.md").Should().Contain("AGENTS.md").And.NotContain("SPECKIT").And.NotContain("current plan");
    }
}
