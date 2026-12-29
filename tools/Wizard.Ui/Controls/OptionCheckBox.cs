namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>
/// A check box for a title with more text below it. WinUI centers the box on all of the text, so in two columns the
/// boxes wouldn't line up. Here it sits next to the title.
/// </summary>
public sealed partial class OptionCheckBox : CheckBox
{
    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("NormalRectangle") is FrameworkElement { Parent: FrameworkElement box })
        {
            box.VerticalAlignment = VerticalAlignment.Top;
            box.Margin = new(0, Padding.Top, 0, 0);
        }
    }
}
