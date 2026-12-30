using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;
using AppTemplate.Shells;

namespace AppTemplate.Views;

public partial class SampleNotesViewBase : ViewBase<SampleNotesViewModel> { }

[NavigationInfo(NavigationSection.Notes, NavigationTransition.Suppress)]
public sealed partial class SampleNotesView : SampleNotesViewBase, IEmptyDetails
{
    public SampleNotesView() => InitializeComponent();
}
