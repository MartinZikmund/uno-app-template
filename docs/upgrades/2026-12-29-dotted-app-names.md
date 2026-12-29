---
title: Give the JSON context a valid name, only for apps with a dot in their name
impact: optional
features: []
platforms: []
---

## Why

An app called `Contoso.Photos` didn't compile. The template put the app's name into the name of a class, which became
`Contoso.PhotosJsonContext`, and a class can't have a dot in its name. The template now leaves the dots out:
`ContosoPhotosJsonContext`.

## Who is affected

Only apps with a dot in their name, such as `Contoso.Photos`. Skip this if yours has none, because nothing changed for it.

If your app builds, you've already renamed the class yourself. Your name works too, but `mzuno-app upgrade --patch` brings
the template's one along, and then there are two. So it's easiest to take the template's name.

## Steps

The examples are for `Contoso.Photos`. With another name, leave the dots out of yours in the same way.

If the build still fails and you haven't changed the class, `mzuno-app upgrade --patch` does it all.

If you renamed the class yourself, do this **before** `mzuno-app upgrade --patch`:

1. Rename your class to `ContosoPhotosJsonContext`, everywhere in `src` and `tests`.
2. Rename its file to `src/Contoso.Photos.Core/Models/ContosoPhotosJsonContext.cs`, and commit.
3. Run the patch. If it reports a conflict in that file, keep your version, because it has your app's own types:

   ```bash
   git checkout --ours -- src/Contoso.Photos.Core/Models/ContosoPhotosJsonContext.cs
   git add src/Contoso.Photos.Core/Models/ContosoPhotosJsonContext.cs
   ```

   It also lists `Contoso.PhotosJsonContext.cs` as skipped. That's fine, you no longer have that file.

If you've already run the patch, you have your own file and a new `ContosoPhotosJsonContext.cs`:

1. In the files with conflict markers, take the lines with `ContosoPhotosJsonContext`.
2. Move your `[JsonSerializable]` attributes and your own types from your file to the new one, and delete yours. Both
   declare `ExampleModel`, so the app doesn't compile until then.
3. Replace your old class name everywhere else in `src` and `tests`.

## Verify

This finds exactly one class:

```bash
git grep -n "class .*PhotosJsonContext" -- src
```

Then build the app and run its tests.
