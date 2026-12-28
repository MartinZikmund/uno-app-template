# Sharing

Let people send a link or a text from your app to another one. `IShareService` opens the system's share sheet, and where
there is none it copies to the clipboard. It returns what happened, because only the page knows how to tell the user.

```csharp
using AppTemplate.Core.Services;

namespace AppTemplate.Core.ViewModels;

public partial class NoteViewModel(IShareService shareService, IStringLocalizer localizer) : ViewModelBase
{
    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? ShareMessage { get; set; }

    [RelayCommand]
    private async Task ShareAsync()
    {
        ShareMessage = await shareService.ShareTextAsync(Title, Text) switch
        {
            ShareResult.Copied => localizer["ShareCopied"],
            ShareResult.Failed => localizer["ShareFailed"],
            _ => null,
        };
    }
}
```

`NoteViewModel` is an example, not a type in this repo. Show `ShareMessage` near the button, for example in an `InfoBar`,
and add [both strings](./localization.md): "Copied to the clipboard" and "Couldn't share this". To share a link, call
`ShareAsync(title, uri)` with an absolute address.

## Things to know

- **`Opened` isn't "shared".** The user can still close the share sheet, and the app doesn't find out.
- **Always give a title.** Windows can't share without one. It isn't part of the shared text, so repeat it there if the
  text makes no sense without it. The clipboard gets only the text or the link.
- **Call it on the UI thread, straight from a click.** Browsers only open the share sheet, or allow copying, right after
  the user did something, so load what you want to share before the click.

## What each platform does

| Platform | What happens |
| --- | --- |
| Windows (WinUI), Android, iOS | The share sheet |
| WebAssembly | The browser's share sheet. Browsers without the [Web Share API](https://developer.mozilla.org/docs/Web/API/Web_Share_API), such as Firefox on a computer, and pages without HTTPS: the clipboard. |
| Desktop on Windows, macOS and Linux | The clipboard. Uno has no share sheet there. |
| tvOS | **Nothing.** Apple TV has neither, so the result is always `Failed`. Hide the button. |

`ShareService` in `AppTemplate.Core` decides what to use. The platform part is `SharePlatform` in the app project.
