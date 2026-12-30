# The browser's Back button

On the web, the browser's own Back button goes back a page in your app, and so do Alt+Left and a swipe back on a phone. On the
page the app started with, or once the way back is cleared, it leaves the app, as on any website.

It works in every shell, and with every page you open through `INavigationService`. There's nothing to add for a new page.

## How it works

The browser's history gets an entry for each page your app can go back to, up to ten.
[`BrowserBack`](../src/AppTemplate.Core/Navigation/BrowserBack.cs) keeps the two in step:

- When the browser moves back, the app goes back as many pages.
- When the app goes back itself, clears the way back or shows another tab, the browser follows.
- When the `#fragment` of the address changes, the page stays, and Back takes the fragment away first, as on any website.

Browsers move only a moment later, and people can press Back in between. So `BrowserBack` keeps count of the presses and of its
own moves, and starts no other move back until the last one is done. It only adds entries when a page opens, because Chrome and
Edge skip what an app adds after Back, until the next click.

The app goes back through Uno's `SystemNavigationManager.BackRequested`, as on Android:

- An open dialog or menu closes first, and the page stays.
- A page that cancels `OnNavigatingFrom` stays open, and Back asks it again the next time.
- Your own handlers of that event run too. Set `Handled` if yours did something.

**Don't set `AppViewBackButtonVisibility`.** That's how Uno does the same, and both would write to the browser's history. Uno
adds its entry again on every Back, and Chrome and Edge skip an entry that was added without a click. So with Uno's, pressing Back
twice in a row leaves the app, no matter how many pages there are to go back to.

Each entry has its number in `history.state.appPosition`. If a script of yours changes `history.state`, keep that property. And
don't let it call `pushState` or change the `#fragment` by itself: without a click, Back can then leave the app.

`BrowserHistory` calls a function of Uno's that isn't documented. If Back does nothing in the browser after an update of Uno,
look at `RequestBack` there.

## What it can't do

- **Stay in the app on its first page.** Back leaves from there, also while a dialog is open.
- **Hold out against a burst of presses.** When a page refuses to be left, or a dialog closes instead, the browser needs a moment
  to get back in step. With only a page to go back to, four presses with no pause in between can still leave the app, and fewer
  if it's busy. So save what people mustn't lose as they type, and don't only refuse.
- **Count every press while the app moves by itself.** If people press the browser's Back within a second of the app's own, that
  press may do nothing, rather than go back a page too many.
- **Go forward.** The browser's Forward button may look enabled after Back, but the app stays where it is.
- **Remember the way back after a reload.** The app starts on its first page again, and Back leaves from there.
- **Go back from a page that opened by itself.** Before the first click, tap or key press, browsers skip what an app adds to
  the history, so Back leaves the app.
- **Link to a page.** The address stays the same on every page.
