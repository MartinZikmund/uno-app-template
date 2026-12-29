#if __ANDROID__ || __IOS__ || __TVOS__
using AppTemplate.Core.Services.Secrets;
#if __IOS__ || __TVOS__
using Security;
#endif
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

    protected override string? Read(string name) => Find(OpenVault(), name)?.Password;

    protected override void Write(string name, string value) => OpenVault().Add(new(Resource, name, value));

    protected override void Delete(string name)
    {
        var vault = OpenVault();
        if (Find(vault, name) is { } credential)
        {
            vault.Remove(credential);
        }
    }

    private static PasswordVault OpenVault()
    {
#if __IOS__ || __TVOS__
        // Uno keeps it to itself when it can't read the Keychain. Removing a secret on a locked iPhone would then do nothing
        // and report success. Checked on both sides, because the iPhone can lock while Uno reads.
        ThrowIfKeychainIsClosed();
        PasswordVault vault = new();
        ThrowIfKeychainIsClosed();
        return vault;
#else
        return new();
#endif
    }

#if __IOS__ || __TVOS__
    /// <summary>Asks for Uno's entry the way Uno does.</summary>
    private static void ThrowIfKeychainIsClosed()
    {
        using SecRecord query = new(SecKind.GenericPassword) { Account = "uno_passwordvault" };
        using var entry = SecKeyChain.QueryAsRecord(query, out var status);
        if (status is not (SecStatusCode.Success or SecStatusCode.ItemNotFound))
        {
            throw new InvalidOperationException($"The Keychain returned status {(int)status}.");
        }
    }

#endif

    // Asking the vault for one that isn't there throws a plain Exception.
    private static PasswordCredential? Find(PasswordVault vault, string name) => vault.RetrieveAll()
        .FirstOrDefault(credential => credential.Resource == Resource && credential.UserName == name);
}
#endif
