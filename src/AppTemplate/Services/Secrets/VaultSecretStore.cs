#if __ANDROID__ || __IOS__ || __TVOS__
using AppTemplate.Core.Services.Secrets;
using Windows.Security.Credentials;

namespace AppTemplate.Services.Secrets;

/// <summary>
/// Uno's password vault: a file encrypted with a key from Android's Keystore, or an entry in Apple's Keychain. Only this
/// app can open either.
/// </summary>
/// <remarks>
/// Every call opens the vault again. Uno reads it once, when it's created, and takes one it can't read for empty, so one that
/// was created while the phone was locked would stay empty.
/// </remarks>
internal sealed class VaultSecretStore : SecretStoreBase
{
    private const string Resource = "Secrets";

    protected override string? Read(string name) => Find(new(), name)?.Password;

    protected override void Write(string name, string value) => new PasswordVault().Add(new(Resource, name, value));

    protected override void Delete(string name)
    {
        PasswordVault vault = new();
        if (Find(vault, name) is { } credential)
        {
            vault.Remove(credential);
        }
    }

    // Asking the vault for one that isn't there throws a plain Exception.
    private static PasswordCredential? Find(PasswordVault vault, string name) => vault.RetrieveAll()
        .FirstOrDefault(credential => credential.Resource == Resource && credential.UserName == name);
}
#endif
