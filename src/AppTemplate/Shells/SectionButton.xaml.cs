using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;

namespace AppTemplate.Shells;

/// <summary>
/// A section as an icon above its title.
/// </summary>
public sealed partial class SectionButton : Button
{
    private readonly bool _isInSideBar;

    /// <param name="isInSideBar">Whether the mark of the open section is beside it, instead of below.</param>
    /// <param name="isIconOnly">Whether the title is only in the tooltip.</param>
    public SectionButton(string title, string glyph, bool isInSideBar = false, bool isIconOnly = false)
    {
        Title = title;
        Glyph = glyph;
        _isInSideBar = isInSideBar;
        InitializeComponent();
        AutomationProperties.SetName(this, title);
        if (isIconOnly)
        {
            // The margin is as high as what's below the icon, so it's in the middle.
            Icon.Margin = new(0, 7, 0, 0);
            TitleText.Visibility = Visibility.Collapsed;
            ToolTipService.SetToolTip(this, title);
        }

        // Uno doesn't raise it for an ellipsis yet: https://github.com/unoplatform/uno/issues/26137
        TitleText.IsTextTrimmedChanged += (_, _) => ToolTipService.SetToolTip(this, TitleText.IsTextTrimmed ? title : null);
        (isInSideBar ? MarkBelow : MarkBeside).Visibility = Visibility.Collapsed;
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
            Style = (Style)Resources[!value ? "NormalStyle" : _isInSideBar ? "SelectedInSideBarStyle" : "SelectedStyle"];
            MarkBelow.Opacity = MarkBeside.Opacity = value ? 1 : 0;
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
