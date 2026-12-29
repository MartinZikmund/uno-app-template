using Uno.Foundation;
using Uno.UI.Hosting;

// Screen readers pick the voice by it, and the page Uno generates has none.
WebAssemblyRuntime.InvokeJS("document.documentElement.lang = 'en'");

// The page and the API share an origin, locally and in a hosted preview, so relative addresses are all the client needs.
Uri server = new(WebAssemblyRuntime.InvokeJS("location.origin").TrimEnd('/') + "/");

var host = UnoPlatformHostBuilder.Create()
    .App(() => new MZikmund.UnoApp.WizardUi.App(server))
    .UseWebAssembly()
    .Build();

await host.RunAsync();
