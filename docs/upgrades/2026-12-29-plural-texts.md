---
title: Pick the right text for a number, such as "1 week" or "3 weeks"
impact: optional
features: []
platforms: []
---

## Why

A text like `{0} weeks` is wrong for 1, and Czech has four forms: 1 týden, 3 týdny, 5 týdnů and 1,5 týdne.
`_localizer.Plural("Weeks", count)` picks the text that fits, from the keys `Weeks_One`, `Weeks_Few`, `Weeks_Many` and
`Weeks_Other`. A test finds a form that a language needs but doesn't have.

## Who is affected

Apps that show texts with a number. **If your app has its own helper for this, keep it and skip this note.** Nothing else
depends on it. If `mzuno-app upgrade --patch` has added `PluralForm.cs`, `PluralText.cs`, `PluralTextTests.cs` and
`ResourceFileTests.Plurals.cs`, delete those four.

## Steps

Replace `AppTemplate` with your app's name in every file you copy.

1. Copy [`PluralForm.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/Localization/PluralForm.cs)
   and [`PluralText.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/Localization/PluralText.cs)
   to `src/AppTemplate.Core/Services/Localization/`. Remove the `//#if (czech)` and `//#endif` lines, and the `"cs"` lines
   between them if your app has no Czech.

2. If your app has texts in other languages, add the rule of each to `FormOf`. Take it from the
   [Unicode CLDR](https://www.unicode.org/cldr/charts/latest/supplemental/language_plural_rules.html). `Plural` throws an
   exception for a language without a rule.

3. Name the language in every `src/AppTemplate/Strings/*/Resources.resw`. This is the one for `en`:

   ```xml
   <data name="ResourceLanguage" xml:space="preserve">
     <value>en</value>
     <comment>Don't translate. The language of this file, which decides the plural forms. See docs/localization.md.</comment>
   </data>
   ```

4. If your app has the test project, copy these files. If your tests use FluentAssertions, change the
   `using AwesomeAssertions;` lines.

   - [`PluralTextTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Localization/PluralTextTests.cs)
     to `tests/AppTemplate.Core.Tests/Localization/`. Remove the `//#if (czech)` and `//#endif` lines, and what is between
     them if your app has no Czech.
   - [`FakeStringLocalizer.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Fakes/FakeStringLocalizer.cs)
     to `tests/AppTemplate.Core.Tests/Fakes/`, if it isn't there yet. The tests above use it.
   - [`ResourceFileTests.Plurals.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Localization/ResourceFileTests.Plurals.cs)
     to `tests/AppTemplate.Core.Tests/Localization/`. It's the second half of `ResourceFileTests.cs`, so your app needs that
     file first: see
     [2026-12-28-translation-tests.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-translation-tests.md).
     If your app has its own tests for translations instead of `ResourceFileTests.cs`, leave this file out, and delete it if
     `mzuno-app upgrade --patch` has added it. The test project doesn't compile with only the second half.

5. Replace texts such as `_localizer["WeeksFormat", weeks]` where you find them.
   [localization.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/localization.md#texts-with-a-number)
   describes the keys.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then delete one form of a text that your code passes to `Plural`, such as `Weeks_One`, and run it again.
`PluralForms_InEveryLanguage_AreComplete` has to fail and name it.
