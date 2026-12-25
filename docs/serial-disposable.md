# Releasing the previous item's resource

Say only the selected item should keep the screen awake. Each time the selection changes, the view model has to release
the previous item's display request, and it's easy to forget one path. `SerialDisposable` from `Uno.Disposables` does it
for you: assigning its `Disposable` property disposes whatever it held before, and assigning `null` just releases it.

## Example

`IDisplayRequestManager` lives in the head project, so this view model does too. `ItemModel` is a placeholder for your own
type.

```csharp
using AppTemplate.Core.ViewModels;
using AppTemplate.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using Uno.Disposables;

namespace AppTemplate.ViewModels;

public partial class ItemListViewModel(IDisplayRequestManager displayRequestManager) : ViewModelBase
{
    private readonly SerialDisposable _displayRequest = new();

    [ObservableProperty]
    public partial ItemModel? SelectedItem { get; set; }

    partial void OnSelectedItemChanged(ItemModel? value) =>
        _displayRequest.Disposable = value is { KeepScreenOn: true }
            ? displayRequestManager.RequestActive()
            : null;

    public override void OnNavigatedFrom() => _displayRequest.Disposable = null;
}
```

For cleanup that isn't an `IDisposable`, such as removing an event handler, wrap it with
`Disposable.Create(() => item.Changed -= OnChanged)`.

## Things to know

- **The new resource is created before the old one is released.** If the two can't exist at the same time, such as an
  exclusive file handle, assign `null` first. If creating the new one throws, the old one stays active.
- **Leaving a page doesn't dispose its view model.** Release the resource in `OnNavigatedFrom`, as above.
- **Don't call `Dispose()` on the `SerialDisposable` if the page can come back.** After that, anything you assign is
  disposed immediately.
