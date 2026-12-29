using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.Services.Secrets;

/// <summary>
/// Files that Windows encrypts for the signed-in user (DPAPI). The Windows password vault would copy them to the user's
/// other PCs, and Uno's desktop app has none.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ProtectedFileSecretStore(string folder, ILogger<ProtectedFileSecretStore> logger) : SecretStoreBase
{
    private readonly string _lockName = Hash(folder);

    protected override string? Read(string name)
    {
        var path = GetPath(name);
        using var _ = LockFiles();
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(
                ProtectedData.Unprotect(File.ReadAllBytes(path), optionalEntropy: null, DataProtectionScope.CurrentUser));
        }
        catch (CryptographicException ex)
        {
            // Another PC or user wrote it, such as when the folder came from a backup.
            logger.LogWarning(ex, "Windows can't decrypt a stored secret any more, so it counts as missing");
            return null;
        }
    }

    protected override void Write(string name, string value)
    {
        var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), optionalEntropy: null, DataProtectionScope.CurrentUser);
        var path = GetPath(name);
        using var _ = LockFiles();
        Directory.CreateDirectory(folder);

        // Moved into place, so a crash can't leave half a file.
        File.WriteAllBytes(path + ".new", encrypted);
        File.Move(path + ".new", path, overwrite: true);
    }

    protected override void Delete(string name)
    {
        var path = GetPath(name);
        using var _ = LockFiles();
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // Hashed, because a name can have characters that a file name can't.
    private string GetPath(string name) => Path.Combine(folder, Hash(name) + ".bin");

    /// <summary>The app can run twice, and Windows doesn't replace a file while the other instance reads it.</summary>
    private FileLock LockFiles() => new(_lockName);

    private sealed class FileLock : IDisposable
    {
        private readonly Mutex _mutex;

        public FileLock(string name)
        {
            _mutex = new(initiallyOwned: false, name);
            try
            {
                _mutex.WaitOne();
            }
            catch (AbandonedMutexException)
            {
                // The other instance ended while it had the lock, which is ours now.
            }
        }

        public void Dispose()
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }
    }
}
