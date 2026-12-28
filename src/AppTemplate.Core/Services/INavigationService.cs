using AppTemplate.Core.Navigation;

namespace AppTemplate.Core.Services;

public interface INavigationService
{
    bool CanGoBack { get; }

    NavigationSection? CurrentSection { get; }

    /// <summary>
    /// Starts navigating in the window's open frame. Call it again when another one is open.
    /// </summary>
    void Initialize();

    void Navigate<TViewModel>();

    void Navigate<TViewModel>(object? parameter);

    bool GoBack();

    void ClearBackStack();
}
