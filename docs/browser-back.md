# The browser's Back button

On the web, the browser's own Back button goes back a page in your app, and so do Alt+Left and a swipe back on a phone. On the
page the app started with, or once the way back is cleared, it leaves the app, as on any website.

It works in every shell, and with every page you open through `INavigationService`. There's nothing to add for a new page.

## How it works

The browser's history gets an entry for each page your app can go back to, up to ten.
[`BrowserBack`](../src/AppTemplate.Core/Navigation/BrowserBack.cs) keeps the two in step:

- When the browser moves back, the app goes back as many pages.
- When the app goes back itself, clears the way back or shows another tab, the browser follows.

The app goes back through Uno's `SystemNavigationManager.BackRequested`, as on Android:

- An open dialog or menu closes first, and the page stays.
- A page that cancels `OnNavigatingFrom` stays open, and Back asks it again the next time.
- Your own handlers of that event run too. Set `Handled` if yours did something.

**Don't set `AppViewBackButtonVisibility`.** That's how Uno does the same, and both would write to the browser's history. Uno
adds its entry again on every Back, and Chrome and Edge skip an entry that was added without a click. So with Uno's, pressing Back
twice in a row leaves the app, no matter how many pages there are to go back to.

`BrowserHistory` calls a function of Uno's that isn't documented. If Back does nothing in the browser after an update of Uno,
look at `RequestBack` there.

## What it can't do

- **Stay in the app on its first page.** Back leaves from there, also while a dialog is open.
- **Hold out against a burst of presses.** When a page refuses to be left, or a dialog closes instead, the browser needs a moment
  to get back in step. Several presses with no pause in between can leave the app if there's only a page or two to go back to,
  and a busy app needs longer. So save what people mustn't lose as they type, and don't only refuse.
- **Count every quick press while pages open.** If people press Back right when the app moves by itself, it may go back a page
  too few rather than one too many.
- **Go forward.** The browser's Forward button may look enabled after Back, but the app stays where it is.
- **Remember the way back after a reload.** The app starts on its first page again, and Back leaves from there.
- **Go back from a page that opened by itself.** Before the first click, tap or key press, browsers skip what an app adds to
  the history, so Back leaves the app.
- **Link to a page.** The address stays the same on every page.
