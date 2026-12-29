using AppTemplate.Core.Infrastructure;

namespace AppTemplate.Services;

public sealed class LauncherService(IApplication application) : ILauncherService
{
    public Task<bool> LaunchUriAsync(Uri uri) => application.OpenLinkAsync(uri);
}
