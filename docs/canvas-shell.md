# Canvas shell

With `--shell canvas`, a page can fill the whole window, also behind the title bar and a phone's notch. The sections, the
page's own tools and the details about something on it float above. That fits a map, a drawing or a photo.

## Say that a page fills the window

A page with an *overlay* fills the window. Every other page starts below the sections, so Settings and your own ordinary
pages need nothing.

The app's first page has an empty overlay, in `MainView.xaml.cs`. Remove that line if it should be an ordinary page:

```csharp
Shells.CanvasShell.SetOverlay(this, new());
```

## Give it tools and details

Both go into the overlay. Say your app has a map, in `MapView.xaml`:

```xml
<local:MapViewBase
    x:Class="AppTemplate.Views.MapView"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:local="using:AppTemplate.Views"
    xmlns:markup="using:AppTemplate.Markup"
    xmlns:shells="using:AppTemplate.Shells">

    <shells:CanvasShell.Overlay>
        <shells:CanvasShellOverlay DetailsTitle="{x:Bind ViewModel.PlaceName, Mode=OneWay}" IsDetailsOpen="{x:Bind ViewModel.IsPlaceOpen, Mode=TwoWay}">
            <shells:CanvasShellOverlay.Tools>
                <CommandBar DefaultLabelPosition="Collapsed">
                    <AppBarButton
                        Command="{x:Bind ViewModel.ZoomInCommand}"
                        Icon="ZoomIn"
                        Label="{markup:Localize Key=ZoomIn}"
                        ToolTipService.ToolTip="{markup:Localize Key=ZoomIn}" />
                </CommandBar>
            </shells:CanvasShellOverlay.Tools>
            <shells:CanvasShellOverlay.Details>
                <TextBlock Text="{x:Bind ViewModel.PlaceDescription, Mode=OneWay}" TextWrapping="Wrap" />
            </shells:CanvasShellOverlay.Details>
        </shells:CanvasShellOverlay>
    </shells:CanvasShell.Overlay>

    <!--  The map itself  -->
    <Grid />
</local:MapViewBase>
```

The view model opens the details, for example when someone chooses a place:

```csharp
public partial class MapViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string PlaceName { get; set; } = "";

    [ObservableProperty]
    public partial string PlaceDescription { get; set; } = "";

    [ObservableProperty]
    public partial bool IsPlaceOpen { get; set; }

    [RelayCommand]
    private void ZoomIn()
    {
    }
}
```

| Property | What it is |
|---|---|
| `Tools` | Any element. A `CommandBar` moves what doesn't fit under its "..." button by itself |
| `Details` | Any element. It scrolls when there isn't enough room, so don't put it into a `ScrollViewer` |
| `DetailsTitle` | The heading above the details, next to the button that closes them |
| `IsDetailsOpen` | Whether the details show. Turns `false` when people close them |

Leave out what the page doesn't need. Use `x:Bind` in there, because the shell shows these elements outside the page.

`MapView`, its view model and its texts are only an example, they aren't in the app.

## Where things are

| | From 640 | Phone, below 640 |
|---|---|---|
| Sections | Top left, as icons | The same |
| Full screen (Windows and Linux), and footer sections such as Settings | Top right | The same |
| Tools | Bottom, in the middle | The same |
| Details | A card on the right | A sheet above the tools |

The sections stay at the top on phones, unlike in the other shells. The bottom, which the thumb reaches best, is for the
tools, because people use them all the time and change the section rarely. Sections that don't fit go under "More".

The page is behind all of this, also behind a phone's status bar and the on-screen keyboard. What floats keeps clear of them.
So don't put anything important at the very edge of the page. Between the floating parts, the mouse, touch and pen reach
the page.

Everything that floats has an acrylic background, so its text is readable over any page. Use the usual theme brushes for
your tools and details, and don't make their background transparent.

## Full screen

The button, F11 and Esc switch it on Windows and Linux. The button stays at the same place in full screen, on every page.

macOS and browsers have their own full screen, so the shell has no button and no keys for it there. On macOS, it's the
window's green button, and the app's title bar stays. In a browser, it's usually F11. Phones already give the app the whole
screen.

## What it can't do

- **Move out of the way of the touch keyboard on Windows.** WinUI doesn't tell the app where it is. On phones and the web it
  works.
- **Keep a part over all pages.** Tools and details belong to a page and go away with it. For something that should stay, add
  it to `CanvasShell.xaml`.
