using AppTemplate.Core.Services.Secrets;

namespace AppTemplate.Services.Secrets;

/// <summary>Picks the place where this platform keeps secrets. See docs/secret-store.md.</summary>
internal static class SecretStores
{
    public static ISecretStore Create(IServiceProvider services)
    {
#if __ANDROID__ || __IOS__ || __TVOS__
        return new VaultSecretStore();
#else
#if WINDOWS || __DESKTOP__
        if (OperatingSystem.IsWindows())
        {
            return new ProtectedFileSecretStore(
                Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "Secrets"),
                services.GetRequiredService<ILogger<ProtectedFileSecretStore>>());
        }

#endif
#if __DESKTOP__
        if (OperatingSystem.IsMacOS())
        {
            return new KeychainSecretStore(Windows.ApplicationModel.Package.Current.Id.Name);
        }

#endif
        return new MemorySecretStore();
#endif
    }
}
