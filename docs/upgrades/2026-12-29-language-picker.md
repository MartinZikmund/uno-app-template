---
title: Let people choose the app's language in Settings
impact: optional
features: []
platforms: []
---

## Why

Some people want an app in another language than their system's. Settings now has a **Language** card under **Theme**, with
"System default" and the app's languages. The choice counts from the next start, and Settings says so.

## Who is affected

Apps with at least two languages that want this. If your app already has its own language picker, compare it with this one:
dates, numbers and the texts inside WinUI's controls should be in the chosen language too, and there should be a way back to
the system's language.

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate -o ../fresh-app
   ```

2. Copy these files into your app:

   - `src/AppTemplate/App.Language.cs`
   - `src/AppTemplate.Core/Services/Localization/AppLanguage.cs` and `LanguageChoice.cs`
   - `tests/AppTemplate.Core.Tests/Fakes/FakeLanguages.cs`
   - `tests/AppTemplate.Core.Tests/Localization/LanguageChoiceTests.cs`
   - `tests/AppTemplate.Core.Tests/ViewModels/SettingsViewModelLanguageTests.cs`
   - `docs/language-picker.md`

3. In `src/AppTemplate.Core/Services/Settings/IAppPreferences.cs`, add:

   ```csharp
   /// <summary>Such as "cs", or empty for the system's language.</summary>
   string Language { get; set; }
   ```

   And in `src/AppTemplate/Services/Settings/AppPreferences.cs`:

   ```csharp
   private const string LanguageKey = "AppLanguage";
   public string Language
   {
       get => _preferences.Get(LanguageKey, "");
       set => _preferences.Set(LanguageKey, value);
   }
   ```

   A class of yours that implements `IAppPreferences`, such as a fake for tests, needs the property as well.

4. In `src/AppTemplate/App.xaml.cs`, call it before `InitializeComponent`:

   ```diff
   +ApplyChosenLanguage();
    this.InitializeComponent();
   ```

   After `IoC.SetProvider(Host.Services);`, add this. It forgets a chosen language that an update has dropped, also if nobody
   opens Settings:

   ```csharp
   Host.Services.GetRequiredService<LanguageChoice>();
   ```

   In `RegisterServices`, add this line, and `using AppTemplate.Core.Services.Localization;` at the top of the file:

   ```csharp
   services.AddSingleton<LanguageChoice>();
   ```

5. In `src/AppTemplate.Core/ViewModels/SettingsViewModel.cs`, add a `LanguageChoice languageChoice` parameter to the
   constructor and keep it in a `_languageChoice` field. In `OnNavigatedTo`, read it next to the theme:

   ```diff
    Theme = _appPreferences.Theme;
   +Language = _languageChoice.Selected;
   ```

   Then add:

   ```csharp
   public bool CanChooseLanguage => _languageChoice.IsAvailable;

   public IReadOnlyList<AppLanguage> LanguageOptions => _languageChoice.Languages;

   [ObservableProperty]
   public partial AppLanguage? Language { get; set; }

   partial void OnLanguageChanged(AppLanguage? value)
   {
       if (_isInitializing || value is null)
       {
           return;
       }

       _languageChoice.Selected = value;
       OnPropertyChanged(nameof(LanguageNeedsRestart));
   }

   public bool LanguageNeedsRestart => _languageChoice.NeedsRestart;
   ```

   Tests that create a `SettingsViewModel` can pass `FakeLanguages.Choice()`.

6. Add the card and the message to `src/AppTemplate/Views/SettingsView.xaml`, after the card with the theme:

   ```xml
   <toolkit:SettingsCard Header="{markup:Localize Key=Language}" Visibility="{x:Bind ViewModel.CanChooseLanguage}">
       <toolkit:SettingsCard.HeaderIcon>
           <FontIcon Glyph="&#xF2B7;" />
       </toolkit:SettingsCard.HeaderIcon>
       <ComboBox
           AutomationProperties.AutomationId="LanguageComboBox"
           ItemsSource="{x:Bind ViewModel.LanguageOptions}"
           SelectedItem="{x:Bind ViewModel.Language, Mode=TwoWay}" />
   </toolkit:SettingsCard>
   <InfoBar
       AutomationProperties.AutomationId="LanguageRestartInfoBar"
       IsClosable="False"
       IsOpen="{x:Bind ViewModel.LanguageNeedsRestart, Mode=OneWay}"
       Message="{markup:Localize Key=LanguageNeedsRestart}"
       Severity="Informational"
       Visibility="{x:Bind ViewModel.LanguageNeedsRestart, Mode=OneWay}" />
   ```

   The texts go into every `Resources.resw` you ship. The template's
   [Czech file](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Strings/cs/Resources.resw) has
   them too.

   ```xml
   <data name="Language" xml:space="preserve">
     <value>Language</value>
   </data>
   <data name="SystemLanguage" xml:space="preserve">
     <value>System default</value>
   </data>
   <data name="LanguageNeedsRestart" xml:space="preserve">
     <value>Restart the app to change the language.</value>
   </data>
   ```

7. Only with the web head: in `src/AppTemplate/AppTemplate.csproj`, add this, or a language that the browser doesn't use gets
   English dates and numbers. It makes the first download up to 200 KB larger.

   ```xml
   <PropertyGroup Condition="'$(IsBrowserWasm)' == 'true'">
       <BlazorWebAssemblyLoadAllGlobalizationData>true</BlazorWebAssemblyLoadAllGlobalizationData>
   </PropertyGroup>
   ```

8. In `.template-state.json`, add `"languagePicker": "True"` to `options`, so that later upgrades include it.
9. Delete the new app.

## Verify

Run the app, open Settings and choose another language. A message asks for a restart. After it, all texts are in that
language. Choose "System default" and restart once more: the app is back in the system's language.

How it works is in
[docs/language-picker.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/language-picker.md).
