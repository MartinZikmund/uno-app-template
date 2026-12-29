using AppTemplate.Core.Navigation;

namespace AppTemplate.Core.Services;

public interface INavigationService
{
    bool CanGoBack { get; }

    /// <summary>
    /// The section of the open page. A page without <see cref="NavigationInfoAttribute"/> belongs to the one it was opened from.
    /// </summary>
    NavigationSection? CurrentSection { get; }

    /// <summary>Whether the open frame shows a page. That page may have no section.</summary>
    bool HasPage { get; }

    /// <summary>
    /// Starts navigating in the window's open frame. Call it again when another one is open.
    /// </summary>
    void Initialize();

    void Navigate<TViewModel>();

    void Navigate<TViewModel>(object? parameter);

    /// <summary>
    /// Returns <see langword="false"/> when there's no page to go back to, or when the open one refused to be left.
    /// </summary>
    bool GoBack();

    void ClearBackStack();
}
