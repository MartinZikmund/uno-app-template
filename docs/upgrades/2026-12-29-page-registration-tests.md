---
title: Test that every page is registered
impact: recommended
features: [tests]
platforms: []
---

## Why

A page needs two lines in `App.RegisterServices`: one that adds its view model to the services, and one that tells the
navigation which view belongs to it. Without either, the app compiles and starts, because `ValidateOnBuild` knows nothing
about pages. It fails when somebody opens the page. Such a line is easily lost in a merge.

These tests find it. They read the app's code, so they cover a new page without a change.

## Who is affected

Every app with the test project. Skip this if a source generator writes your registrations. The tests don't see its output.

## Steps

1. Copy [`PageRegistrationTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Navigation/PageRegistrationTests.cs)
   to `tests/AppTemplate.Core.Tests/Navigation/`, and replace `AppTemplate` in it with your app's name. If your tests use
   FluentAssertions, change the `using AwesomeAssertions;` line.

2. If your views derive from something other than `ViewBase<TViewModel>`, or your app doesn't use `RegisterView` and
   `Navigate<TViewModel>()`, change the patterns at the end of the file.

3. Run the tests, and add the registrations they miss.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then take `services.AddTransient<SettingsViewModel>();` out of `App.xaml.cs` and run it again.
`ViewModels_OfViews_AreServices` has to fail and name `SettingsViewModel`. Put the line back.
