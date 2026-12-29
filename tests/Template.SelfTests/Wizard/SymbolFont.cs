using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace Template.SelfTests.Wizard;

/// <summary>
/// The symbol font a browser gets. It has far fewer icons than Segoe Fluent Icons on Windows, and shows an empty box for
/// the others.
/// </summary>
internal static class SymbolFont
{
    public static IReadOnlySet<char> ReadCharacters()
    {
        var font = File.ReadAllBytes(FindFile());

        int Number(int at) => BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(at));
        int Offset(int at) => (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(at));

        // The table directory, then the first subtable of "cmap". Its format 4 lists ranges of characters.
        var entry = Enumerable.Range(0, Number(4)).Select(i => 12 + (i * 16)).Single(at => Encoding.ASCII.GetString(font, at, 4) == "cmap");
        var cmap = Offset(entry + 8);
        var table = cmap + Offset(cmap + 8);
        if (Number(table) != 4)
        {
            throw new InvalidDataException("The symbol font lists its characters in another format now.");
        }

        var segments = Number(table + 6);
        HashSet<char> characters = [];
        for (var i = 0; i < segments; i += 2)
        {
            var last = Number(table + 14 + i);
            for (var character = Number(table + 16 + segments + i); character <= last && character < 0xFFFF; character++)
            {
                characters.Add((char)character);
            }
        }

        return characters;
    }

    private static string FindFile()
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(WizardTestData.RepoRoot, "tests", "Template.SelfTests", "obj", "project.assets.json")));
        var package = assets.RootElement.GetProperty("libraries").EnumerateObject()
            .Single(library => library.Name.StartsWith("Uno.Fonts.Fluent/", StringComparison.OrdinalIgnoreCase)).Value;
        var file = package.GetProperty("files").EnumerateArray().Select(item => item.GetString()!).Single(item => item.EndsWith(".ttf", StringComparison.Ordinal));
        return assets.RootElement.GetProperty("packageFolders").EnumerateObject()
            .Select(folder => Path.Combine(folder.Name, package.GetProperty("path").GetString()!, file))
            .First(File.Exists);
    }
}
