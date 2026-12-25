using UIKit;
using Uno.Storage;
using Uno.UI.Hosting;

namespace AppTemplate.iOS;

public class EntryPoint
{
    // This is the main entry point of the application.
    public static void Main(string[] args)
    {
        // Uno 7 keeps settings in a new place. Move the ones Uno 6 saved before creating App, which already reads some.
        try
        {
            ApplicationDataMigrator.MigrateSettings();
        }
        catch (IOException)
        {
            // The old values are still in place, so the next launch tries again.
        }

        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseAppleUIKit()
            .Build();

        host.Run();
    }
}
