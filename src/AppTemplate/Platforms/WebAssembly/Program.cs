using Uno.UI;
using Uno.UI.Hosting;

var host = UnoPlatformHostBuilder.Create()
    .App(() =>
    {
        var app = new AppTemplate.App();

        // Uno shows the app once every font in the default font's list has arrived. Two thirds of Open Sans' list are
        // condensed faces, which this one leaves out. See docs/web-first-load.md.
        if (FeatureConfiguration.Font.DefaultTextFontFamily == "ms-appx:///Uno.Fonts.OpenSans/Fonts/OpenSans.ttf")
        {
            FeatureConfiguration.Font.DefaultTextFontFamily = "ms-appx:///Assets/Fonts/OpenSansWeb.ttf";
        }

        return app;
    })
    .UseWebAssembly()
    .Build();

await host.RunAsync();
