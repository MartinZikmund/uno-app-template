using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;

namespace AppTemplate.Views;

public partial class SampleItemViewBase : ViewBase<SampleItemViewModel> { }

[NavigationInfo(NavigationSection.Folders, NavigationTransition.Entrance)]
public sealed partial class SampleItemView : SampleItemViewBase
{
    public SampleItemView() => InitializeComponent();
}
