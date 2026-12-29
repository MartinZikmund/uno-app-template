using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace AppTemplate.Core.Services.Secrets;

/// <summary>The user's keychain, for the desktop app on macOS. Uno's password vault isn't available there.</summary>
/// <param name="service">What the keychain files the entries under. The app's id, so Dev and Prod builds stay apart.</param>
[SupportedOSPlatform("macos")]
public sealed class KeychainSecretStore(string service) : SecretStoreBase
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    private const int DuplicateItem = -25299;
    private const int ItemNotFound = -25300;

    protected override string? Read(string name)
    {
        using var query = FindEntry(name);
        query.Set("kSecReturnData", GetConstant(CoreFoundation, "kCFBooleanTrue"));

        var status = SecItemCopyMatching(query.Handle, out var data);
        if (status == ItemNotFound)
        {
            return null;
        }

        ThrowIfFailed(status);
        try
        {
            var bytes = new byte[CFDataGetLength(data)];
            Marshal.Copy(CFDataGetBytePtr(data), bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            CFRelease(data);
        }
    }

    protected override void Write(string name, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        using var entry = FindEntry(name);
        using Attributes change = new();
        change.Set("kSecValueData", bytes);

        var status = SecItemUpdate(entry.Handle, change.Handle);
        if (status == ItemNotFound)
        {
            using var added = FindEntry(name);
            added.Set("kSecValueData", bytes);
            status = SecItemAdd(added.Handle, 0);
            if (status == DuplicateItem)
            {
                // Another instance of the app added it in the meantime.
                status = SecItemUpdate(entry.Handle, change.Handle);
            }
        }

        ThrowIfFailed(status);
    }

    protected override void Delete(string name)
    {
        using var entry = FindEntry(name);
        var status = SecItemDelete(entry.Handle);
        if (status != ItemNotFound)
        {
            ThrowIfFailed(status);
        }
    }

    private Attributes FindEntry(string name)
    {
        Attributes attributes = new();
        attributes.Set("kSecClass", GetConstant(Security, "kSecClassGenericPassword"));
        attributes.Set("kSecAttrService", service);
        attributes.Set("kSecAttrAccount", name);
        return attributes;
    }

    // `security error <status>` in a terminal says what it means.
    private static void ThrowIfFailed(int status)
    {
        if (status != 0)
        {
            throw new InvalidOperationException($"The keychain returned status {status}.");
        }
    }

    private static nint GetConstant(string library, string name) => Marshal.ReadIntPtr(GetAddress(library, name));

    private static nint GetAddress(string library, string name) => NativeLibrary.GetExport(NativeLibrary.Load(library), name);

    /// <summary>A CFMutableDictionary. It keeps its own reference to what's put in.</summary>
    private sealed class Attributes : IDisposable
    {
        public nint Handle { get; } = CFDictionaryCreateMutable(
            0, 0, GetAddress(CoreFoundation, "kCFTypeDictionaryKeyCallBacks"), GetAddress(CoreFoundation, "kCFTypeDictionaryValueCallBacks"));

        public void Set(string key, nint value) => CFDictionarySetValue(Handle, GetConstant(Security, key), value);

        public void Set(string key, string value) => SetAndRelease(key, CFStringCreateWithCharacters(0, value, value.Length));

        public void Set(string key, byte[] value) => SetAndRelease(key, CFDataCreate(0, value, value.Length));

        public void Dispose() => CFRelease(Handle);

        private void SetAndRelease(string key, nint value)
        {
            Set(key, value);
            CFRelease(value);
        }
    }

    [DllImport(Security)]
    private static extern int SecItemCopyMatching(nint query, out nint result);

    [DllImport(Security)]
    private static extern int SecItemAdd(nint attributes, nint result);

    [DllImport(Security)]
    private static extern int SecItemUpdate(nint query, nint attributesToUpdate);

    [DllImport(Security)]
    private static extern int SecItemDelete(nint query);

    [DllImport(CoreFoundation)]
    private static extern nint CFDictionaryCreateMutable(nint allocator, nint capacity, nint keyCallBacks, nint valueCallBacks);

    [DllImport(CoreFoundation)]
    private static extern void CFDictionarySetValue(nint dictionary, nint key, nint value);

    [DllImport(CoreFoundation, CharSet = CharSet.Unicode)]
    private static extern nint CFStringCreateWithCharacters(nint allocator, string characters, nint length);

    [DllImport(CoreFoundation)]
    private static extern nint CFDataCreate(nint allocator, byte[] bytes, nint length);

    [DllImport(CoreFoundation)]
    private static extern nint CFDataGetLength(nint data);

    [DllImport(CoreFoundation)]
    private static extern nint CFDataGetBytePtr(nint data);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(nint reference);
}
