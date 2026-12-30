using AppTemplate.Core.ViewModels;
using Microsoft.UI.Xaml.Automation;

namespace AppTemplate.Shells;

/// <summary>
/// A section as a big tile. Its colors are in SectionTile.xaml, and tiles take them in turn.
/// </summary>
public sealed partial class SectionTile : Button
{
    private const int Colors = 6;

    public SectionTile(SectionItem section, int index)
    {
        Title = section.Title;
        Glyph = section.Glyph;
        InitializeComponent();
        Style = (Style)Resources[$"Tile{(index % Colors) + 1}Style"];
        AutomationProperties.SetName(this, section.Title);
        AutomationProperties.SetAutomationId(this, section.AutomationId);
    }

    public string Title { get; }

    public string Glyph { get; }
}
