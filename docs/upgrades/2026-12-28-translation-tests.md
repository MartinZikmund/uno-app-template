---
title: Test that every text exists in every language
impact: recommended
features: [tests]
platforms: []
---

## Why

A key that's missing from `Resources.resw`, or misspelled in XAML or code, shows up in the app as `???key???`. The build
doesn't notice, so it's often a user who finds it. A translation that lost its `{0}` goes unnoticed in the same way.

These tests find such mistakes. They need no list of languages or keys, so they keep working when you add either.

## Who is affected

Every app with the test project. Skip this if your app already has tests for all of this.

## Steps

1. Copy [`ResourceFileTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Localization/ResourceFileTests.cs)
   to `tests/AppTemplate.Core.Tests/Localization/`, and replace `AppTemplate` in it with your app's name. If your tests use
   FluentAssertions, change the `using AwesomeAssertions;` line.

2. If your app shows more enums with `EnumLocalizationConverter`, add a row for each to `Keys_OfEnumValues_Exist`:

   ```csharp
   [DataRow(typeof(ElementTheme))]
   [DataRow(typeof(YourEnum))]
   ```

3. Run the tests and fix what they find in your `.resw` files, XAML and code. Adapt the tests instead if your app differs
   on purpose:

   - **Unfinished languages:** if you publish translations with gaps, remove `Keys_InEveryLanguage_AreTheSame`. Those texts
     then appear in the default language.
   - **More `.resw` files:** the tests read `Resources.resw` only. Load the others in `LoadTexts` under the keys your code uses.
   - **Another name for the localizer:** the tests look for a variable called `localizer` or `_localizer`. Change the
     pattern above `LocalizerKey` if yours has another name.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then change a key in a XAML file and run it again. `Keys_UsedInXaml_Exist` has to fail and name that key and file.
