using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;

namespace AppTemplate.Shells;

/// <summary>
/// A section as an icon above its title.
/// </summary>
public sealed partial class SectionButton : Button
{
    public SectionButton(string title, string glyph)
    {
        Title = title;
        Glyph = glyph;
        InitializeComponent();
        AutomationProperties.SetName(this, title);
        IsSelected = false;
    }

    public string Title { get; }

    public string Glyph { get; }

    public bool IsSelected
    {
        get;
        set
        {
            field = value;
            Style = (Style)Resources[value ? "SelectedStyle" : "NormalStyle"];
            SelectionIndicator.Opacity = value ? 1 : 0;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    // Tells screen readers which section is open.
    private sealed partial class Peer(SectionButton owner) : ButtonAutomationPeer(owner), ISelectionItemProvider
    {
        public bool IsSelected => owner.IsSelected;

        public IRawElementProviderSimple? SelectionContainer => null;

        public void Select() => Invoke();

        public void AddToSelection() => Invoke();

        public void RemoveFromSelection()
        {
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TabItem;

        protected override object GetPatternCore(PatternInterface patternInterface)
            => patternInterface == PatternInterface.SelectionItem ? this : base.GetPatternCore(patternInterface);
    }
}
