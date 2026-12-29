namespace AppTemplate.Core.Services.Secrets;

/// <summary>
/// Keeps small secrets, such as a sign-in token, in the place each system has for them. See docs/secret-store.md for what
/// that is, and who can still read them there.
/// </summary>
/// <remarks>Names aren't secret: errors contain them. Don't use two that only differ in case.</remarks>
public interface ISecretStore
{
    /// <summary>False where there's no safe place: secrets stay in memory, and are gone when the app closes.</summary>
    bool IsPersistent { get; }

    /// <returns>Null when there's no such secret, or when this device can't read it any more.</returns>
    /// <exception cref="SecretStoreException">The system couldn't read it.</exception>
    Task<string?> GetAsync(string name);

    /// <summary>Adds the secret, or replaces it.</summary>
    /// <exception cref="SecretStoreException">The system couldn't save it.</exception>
    Task SetAsync(string name, string value);

    /// <summary>Does nothing when there's no such secret.</summary>
    /// <remarks>
    /// On Android, a store that can't be read looks empty, so the secret can still be there afterwards. Have the server revoke
    /// a token too.
    /// </remarks>
    /// <exception cref="SecretStoreException">The system couldn't remove it.</exception>
    Task RemoveAsync(string name);
}
