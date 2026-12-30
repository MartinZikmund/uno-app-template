namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The page of a note in <see cref="Lists.SampleNotes"/>. Replace it with your own. See docs/lists.md.
/// </summary>
public partial class SampleNoteViewModel : ViewModelBase
{
    /// <param name="parameter">What the note passes to <c>Navigate</c>. Here that's just its title.</param>
    public override void OnNavigatedTo(object? parameter) => PageTitle = parameter as string;
}
