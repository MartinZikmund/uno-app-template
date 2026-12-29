using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Packaging;

[TestClass]
public class CloudflareWorkflowTests
{
    [TestMethod]
    [DataRow("release.yml")]
    [DataRow("wasm-pr-preview.yml")]
    public void HasCloudflare_RequiresTheWholeCredentialSet(string workflow)
    {
        var yaml = File.ReadAllText(Path.Combine(FindRepoRoot(), ".github", "workflows", workflow));

        var line = yaml.Split('\n').Single(l => l.TrimStart().StartsWith("HAS_CLOUDFLARE:", StringComparison.Ordinal));

        line.Should().Contain("secrets.CLOUDFLARE_API_TOKEN != ''").And.Contain("secrets.CLOUDFLARE_ACCOUNT_ID != ''");
    }

    [TestMethod]
    [DataRow("/_framework/icudt_EFIGS.xyuimhy3ww.dat")]
    [DataRow("/_framework/dotnet.native.3vebzgldd6.wasm")]
    [DataRow("/package_9172e010/Uno.Fonts.Fluent/Fonts/uno-fluentui-assets.ttf")]
    public void Headers_FileOfTheApp_GetsEachHeaderFromOneRule(string file)
    {
        var headers = HeadersFor(file);

        // Cloudflare joins what two rules set, and "immutable" twice is no longer a valid Cache-Control.
        headers.Select(h => h.Name).Should().OnlyHaveUniqueItems().And.Contain("Cache-Control");
    }

    [TestMethod]
    public void Headers_CultureData_HasATypeThatCloudflareCompresses()
    {
        var headers = HeadersFor("/_framework/icudt_no_CJK.h0en30vv0c.dat");

        // The only type for binary data that isn't a font or a program on
        // https://developers.cloudflare.com/speed/optimization/content/compression/
        headers.Should().Contain(("Content-Type", "application/x-protobuf"));
    }

    private static List<(string Name, string Value)> HeadersFor(string file)
    {
        List<(string, string)> headers = [];
        var applies = false;
        foreach (var line in File.ReadLines(Path.Combine(FindRepoRoot(), "src", "AppTemplate", "Platforms", "WebAssembly", "wwwroot", "_headers")))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (!char.IsWhiteSpace(line[0]))
            {
                applies = Regex.IsMatch(file, $"^{Regex.Escape(line.Trim()).Replace(@"\*", ".*")}$");
            }
            else if (applies)
            {
                var parts = line.Split(':', 2, StringSplitOptions.TrimEntries);
                headers.Add((parts[0], parts[1]));
            }
        }

        return headers;
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "version.json")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root (version.json) not found.");
    }
}
