using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;

namespace AppTemplate.Views;

public partial class SampleNoteViewBase : ViewBase<SampleNoteViewModel> { }

[NavigationInfo(NavigationSection.Notes, NavigationTransition.Entrance)]
public sealed partial class SampleNoteView : SampleNoteViewBase
{
    public SampleNoteView() => InitializeComponent();
}
