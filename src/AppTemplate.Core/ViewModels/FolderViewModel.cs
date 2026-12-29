using System.ComponentModel;
using AppTemplate.Core.Explorer;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The page of a folder. It's next to the list as long as no item is open.
/// </summary>
public partial class FolderViewModel(ExplorerViewModel explorer) : ViewModelBase
{
    [ObservableProperty]
    public partial FolderNode? Folder { get; private set; }

    /// <param name="parameter">The folder, or <see langword="null"/> for the top level.</param>
    public override void OnNavigatedTo(object? parameter)
    {
        Folder = parameter as FolderNode ?? explorer.Root;
        Folder.PropertyChanged += Folder_PropertyChanged;
        UpdateTitle();
    }

    public override void OnNavigatedFrom() => Folder?.PropertyChanged -= Folder_PropertyChanged;

    // The app may have given it another name.
    private void Folder_PropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateTitle();

    private void UpdateTitle() => PageTitle = Folder?.Folder.Title;
}
