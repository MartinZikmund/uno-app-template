using System.Xml.Linq;
using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class MSBuildConditionTests
{
    /// <summary>
    /// The engine takes a Condition without a $(...) for its own, and drops it or the whole element. Nothing fails when that
    /// happens, so compare what an app gets with what the template has.
    /// </summary>
    [TestMethod]
    public void Default_KeepsEveryMSBuildCondition()
    {
        const string Name = "ContosoNotes";
        var app = TemplateFixture.Generate("msbuild-conditions", Name);
        var files = app.AllFiles().Where(f => Path.GetExtension(f) is ".csproj" or ".props" or ".targets" or ".pubxml").ToList();

        List<string> lost = [];
        foreach (var file in files)
        {
            var source = Conditions(Path.Combine(TemplateFixture.RepoRoot, file.Replace(Name, "AppTemplate"))).ToList();
            foreach (var condition in Conditions(app.Path(file)))
            {
                source.Remove(condition.Replace(Name, "AppTemplate"));
            }

            lost.AddRange(source.Select(condition => $"{file}: {condition}"));
        }

        files.Should().Contain("src/DevAssets.targets");
        lost.Should().BeEmpty("an MSBuild condition needs a $(...) to survive generation");
    }

    private static IEnumerable<string> Conditions(string path) =>
        XDocument.Load(path).Descendants().Select(e => (string?)e.Attribute("Condition")).OfType<string>();
}
