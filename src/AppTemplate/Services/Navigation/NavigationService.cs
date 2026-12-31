using System.Runtime.CompilerServices;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;
using Microsoft.UI.Xaml.Media.Animation;

#if HAS_UNO
using Windows.UI.Core;
#endif

namespace AppTemplate.Services.Navigation;

public sealed class NavigationService : INavigationService
{
    private readonly IFrameProvider _frameProvider;
    private readonly Dictionary<Type, Type> _viewModelToViewMap = new();

    // The section that was open when a frame's way back was cleared. A page without a section still belongs to it.
    private readonly ConditionalWeakTable<Frame, object> _clearedSections = new();

    private bool _initialized;
#if HAS_UNO
    private Frame? _openFrame;
    private bool _backRequestedSubscribed;
#endif
    //#if (hasWasm)
#if __WASM__
    private readonly BrowserBack? _browserBack;
#endif
    //#endif

    public NavigationService(IFrameProvider frameProvider)
    {
        _frameProvider = frameProvider;
        //#if (hasWasm)
#if __WASM__
        if (OperatingSystem.IsBrowser())
        {
            _browserBack = BrowserHistory.Connect();
        }
#endif
        //#endif
    }

    private Frame Frame => _frameProvider.Frame;

    public bool CanGoBack => _initialized && Frame.CanGoBack;

    public NavigationSection? CurrentSection
    {
        get
        {
            if (!_initialized)
            {
                return null;
            }

            // Not remembered from the last navigation: the page may have refused to be left.
            var pages = Frame.BackStack.Select(entry => entry.SourcePageType).Append(Frame.CurrentSourcePageType).OfType<Type>();
            _clearedSections.TryGetValue(Frame, out var cleared);
            return PageSections.Find(pages) ?? (NavigationSection?)cleared;
        }
    }

    public bool HasPage => Frame.Content is not null;

    public void Initialize()
    {
        _initialized = true;
#if HAS_UNO
		if (_openFrame is not null)
		{
			_openFrame.Navigated -= OnFrameNavigated;
		}

		_openFrame = Frame;
		_openFrame.Navigated += OnFrameNavigated;
		UpdateBackRequestedSubscription();
#endif
    }

    public void RegisterView(Type viewType, Type viewModelType)
        => _viewModelToViewMap[viewModelType] = viewType;

    public void Navigate<TViewModel>() => Navigate<TViewModel>(null);

    public void Navigate<TViewModel>(object? parameter)
    {
        if (!_initialized)
        {
            throw new InvalidOperationException("NavigationService not initialized. Call Initialize() first.");
        }

        if (!_viewModelToViewMap.TryGetValue(typeof(TViewModel), out var viewType))
        {
            throw new InvalidOperationException($"No view registered for ViewModel {typeof(TViewModel).Name}.");
        }

        var transitionInfo = GetTransitionInfo(PageSections.GetInfo(viewType)?.Transition ?? NavigationTransition.Default, isForward: true);
        Frame.Navigate(viewType, parameter, transitionInfo);

#if HAS_UNO
		UpdateBackRequestedSubscription();
#endif
    }

    public bool GoBack()
    {
        if (!CanGoBack)
        {
            return false;
        }

        // The page can open another tab, which has a frame of its own.
        var frame = Frame;
        var depth = frame.BackStackDepth;
        var backEntry = frame.BackStack.LastOrDefault();
        var transition = NavigationTransition.Default;

        if (backEntry is not null)
        {
            transition = PageSections.GetInfo(backEntry.SourcePageType)?.Transition ?? NavigationTransition.Default;
        }

        frame.GoBack(GetTransitionInfo(transition, isForward: false));

#if HAS_UNO
		UpdateBackRequestedSubscription();
#endif

        return frame.BackStackDepth < depth;
    }

    public void ClearBackStack()
    {
        if (CurrentSection is { } section)
        {
            _clearedSections.AddOrUpdate(Frame, section);
        }

        Frame.BackStack.Clear();
#if HAS_UNO
		UpdateBackRequestedSubscription();
#endif
    }

    private static NavigationTransitionInfo GetTransitionInfo(NavigationTransition transition, bool isForward)
    {
        return transition switch
        {
            NavigationTransition.DrillIn => new DrillInNavigationTransitionInfo(),
            NavigationTransition.Entrance => new EntranceNavigationTransitionInfo(),
            NavigationTransition.Suppress => new SuppressNavigationTransitionInfo(),
            _ => new SlideNavigationTransitionInfo
            {
#if !HAS_UNO // Uno doesn't implement Effect
                Effect = isForward
                    ? SlideNavigationTransitionEffect.FromRight
                    : SlideNavigationTransitionEffect.FromLeft,
#endif
            },
        };
    }

#if HAS_UNO
	private void OnFrameNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
	{
		UpdateBackRequestedSubscription();
	}

	/// <summary>
	/// Manages BackRequested subscription. On Android 16+, subscribing/unsubscribing
	/// (not just Handled) controls whether the app or system handles the back gesture.
	/// </summary>
	private void UpdateBackRequestedSubscription()
	{
		var manager = SystemNavigationManager.GetForCurrentView();
		if (Frame.CanGoBack && !_backRequestedSubscribed)
		{
			manager.BackRequested += OnBackRequested;
			_backRequestedSubscribed = true;
		}
		else if (!Frame.CanGoBack && _backRequestedSubscribed)
		{
			manager.BackRequested -= OnBackRequested;
			_backRequestedSubscribed = false;
		}
		//#if (hasWasm)
#if __WASM__

		_browserBack?.Update(Frame.BackStackDepth);
#endif
		//#endif
	}

	private void OnBackRequested(object? sender, BackRequestedEventArgs e)
	{
		if (CanGoBack)
		{
			// Also when the page refuses to be left. Android would close the app.
			e.Handled = true;
			GoBack();
		}
	}
#endif
}
