using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;

namespace AppTemplate.Core.Tests.Fakes;

internal sealed class FakeNavigationService : INavigationService
{
    public bool CanGoBack { get; set; }

    public NavigationSection? CurrentSection { get; set; }

    public bool HasPage { get; set; }

    /// <summary>View models navigated to, oldest first.</summary>
    public List<Type> Navigated { get; } = [];

    public void Initialize() { }

    public void Navigate<TViewModel>() => Navigate<TViewModel>(null);

    public void Navigate<TViewModel>(object? parameter)
    {
        Navigated.Add(typeof(TViewModel));
        HasPage = true;
    }

    public bool GoBack() => CanGoBack;

    public void ClearBackStack() { }
}
