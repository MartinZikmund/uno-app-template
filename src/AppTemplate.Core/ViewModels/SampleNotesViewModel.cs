namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The page of the section with <see cref="Lists.SampleNotes"/>. It's next to the list as long as no note is open.
/// </summary>
public partial class SampleNotesViewModel : ViewModelBase
{
    public SampleNotesViewModel(ListsViewModel lists, IStringLocalizer localizer)
    {
        Lists = lists;
        PageTitle = localizer["SampleNotes"];
    }

    public ListsViewModel Lists { get; }
}
