using SQLite;

namespace AppTemplate.Core.Services.Data;

/// <summary>Placeholder model for the sample table. Replace it with your own.</summary>
public sealed partial record ExampleEntry
{
    public int Id { get; init; }

    public DateOnly Date { get; init; }

    public string Title { get; init; } = "";

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>The rules every stored entry must meet, so whatever can be saved can also be backed up and restored.</summary>
public static class ExampleEntryRules
{
    public static bool IsValid(string? title) => !string.IsNullOrWhiteSpace(title);
}

/// <summary>Row shape of the sample table. Dates are ISO text, written via <see cref="IsoDate"/>.</summary>
[Table("ExampleEntries")]
internal sealed class ExampleEntryEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    public string Date { get; set; } = "";

    public string Title { get; set; } = "";

    public string CreatedAt { get; set; } = "";
}
