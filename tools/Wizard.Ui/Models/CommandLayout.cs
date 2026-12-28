namespace MZikmund.UnoApp.WizardUi.Models;

/// <summary>
/// Breaks a long command before an option, and never between its dashes and its name. The text itself stays as it is,
/// so whatever somebody selects and copies still runs: only the space before an option gets wider.
/// </summary>
public static class CommandLayout
{
    /// <summary>What stays together, such as an option with its value. Joined, it's the line again.</summary>
    public static IReadOnlyList<string> Split(string line)
    {
        List<string> pieces = [];
        var start = 0;
        for (var i = 1; i < line.Length; i++)
        {
            if (line[i] == '-' && line[i - 1] == ' ')
            {
                pieces.Add(line[start..i]);
                start = i;
            }
        }

        pieces.Add(line[start..]);
        return pieces;
    }

    /// <summary>How much wider the space after each piece gets. Zero where the next piece still fits on the line.</summary>
    /// <param name="widths">Of the pieces, without the space at their end.</param>
    public static IReadOnlyList<double> Gaps(IReadOnlyList<double> widths, double space, double available)
    {
        var gaps = new double[widths.Count];
        var used = 0.0;
        for (var i = 0; i < widths.Count; i++)
        {
            if (i > 0 && used + widths[i] > available)
            {
                // Nobody knows where a piece that takes several lines ends, so that one gets a whole line.
                gaps[i - 1] = widths[i - 1] > available ? available : Math.Max(0, available - used);
                used = 0;
            }

            used += widths[i] + space;
        }

        return gaps;
    }
}
