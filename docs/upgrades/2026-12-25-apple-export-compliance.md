---
title: Declare export compliance on iOS and tvOS, if it's true for your app
impact: optional
features: []
platforms: [ios, tvos]
---

## Why

`ITSAppUsesNonExemptEncryption` was commented out in the iOS and tvOS `Info.plist`, so App Store Connect asked about encryption
on every upload. The template now sets it to `false` there, as it already did for macOS.

## Who is affected

Apps with the iOS or tvOS head whose `Info.plist` doesn't have the key yet. If yours already has it, keep your value.

## Steps

This is **your** statement to Apple about the app and every library in it, so decide first:

- `false` is right if the only encryption is what Apple's system provides, such as HTTPS through `HttpClient`.
- `false` is **wrong** if the app or a library brings its own, even a standard algorithm: SQLCipher, libsodium, OpenSSL or
  BouncyCastle, for example. Set the key to `true` and follow Apple's
  [Complying with Encryption Export Regulations](https://developer.apple.com/documentation/security/complying-with-encryption-export-regulations).
- Not sure? Leave the key out, and App Store Connect keeps asking.

Then replace the commented-out block in `src/AppTemplate/Platforms/iOS/Info.plist`, and in `Platforms/tvOS/Info.plist` if the
app has it:

```xml
<!-- Export compliance: your statement to Apple about the app and every library in it. False means the only encryption
     is what the system provides, such as HTTPS. Anything else, like SQLCipher or libsodium, makes it wrong.
     https://developer.apple.com/documentation/security/complying-with-encryption-export-regulations -->
<key>ITSAppUsesNonExemptEncryption</key>
<false/>
```

If the app is also in the Mac App Store, `Platforms/Desktop/macOS/Info.plist` has the key as well. Check that the value there is
true for the app too. `MacBundleTests` no longer insists on `false`:

```csharp
[TestMethod]
public void InfoPlist_DeclaresItsUseOfEncryption()
{
    var info = ReadPlist("Info.plist");

    info.Should().ContainKey("ITSAppUsesNonExemptEncryption", "App Store Connect asks on every upload without it");
}
```

## Verify

App Store Connect doesn't ask about encryption for the next build you upload.
