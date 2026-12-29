using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;

namespace AppTemplate.Views;

public partial class FolderViewBase : ViewBase<FolderViewModel> { }

[NavigationInfo(NavigationSection.Folders, NavigationTransition.Suppress)]
public sealed partial class FolderView : FolderViewBase
{
    public FolderView() => InitializeComponent();
}
