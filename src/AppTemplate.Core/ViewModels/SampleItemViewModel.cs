namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The page of an item in <see cref="Explorer.SampleFolders"/>. Replace it with your own ones. See docs/explorer.md.
/// </summary>
public partial class SampleItemViewModel : ViewModelBase
{
    /// <param name="parameter">What the item passes to <c>Navigate</c>. Here that's just its title.</param>
    public override void OnNavigatedTo(object? parameter) => PageTitle = parameter as string;
}
