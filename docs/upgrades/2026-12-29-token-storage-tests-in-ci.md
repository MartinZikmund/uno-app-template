---
title: Test the token storage on Windows and macOS in CI
impact: recommended
features: [secretStore]
platforms: [windows, desktop]
---

## Why

`ISecretStore` uses Windows' encryption and the macOS Keychain, and its tests for them only run on those systems. The `test` job
in `ci.yml` runs on Linux and skips them, so a broken token storage could be merged with every check green.

`ci.yml` now has a second test job, `test-platforms`, which runs the same tests on Windows and, with a desktop head, on macOS.

## Who is affected

Apps with the token storage, a Windows or desktop head, `.github/workflows/ci.yml` and `tests/AppTemplate.Core.Tests`. Skip this if
one of them is missing.

In a private repository `ci.yml` runs only when you start it by hand, so there it costs nothing until you do. Each of the two
then takes 1 to 2 minutes. GitHub counts that as 10 to 20 minutes for macOS and 2 to 4 for Windows.

## Steps

`mzuno-app upgrade --patch` delivers step 1, except where you've changed the same lines.

1. In `.github/workflows/ci.yml`, add this after the `test` job. Leave out `macos-26` if your app has no desktop head:

   ```yaml
     # The tests of the token storage need the system it uses, so the job above skips them. See docs/secret-store.md.
     test-platforms:
       if: github.event.repository.private == false || github.event_name == 'workflow_dispatch'
       timeout-minutes: 10
       strategy:
         fail-fast: false
         matrix:
           os:
             - windows-2025
             - macos-26
       runs-on: ${{ matrix.os }}
       steps:
         - uses: actions/checkout@v7
           with:
             fetch-depth: 0

         # Not setup-dotnet-build: this job needs few packages, and would save them as the cache of the builds.
         - uses: actions/setup-dotnet@v6
           with:
             global-json-file: global.json

         # Only plain .NET, so there are no workloads to install. Windows runners bill at 2x and macOS runners at 10x.
         - name: Leave the platforms out of the Core project
           run: echo '<Project><PropertyGroup><TargetFrameworks>net11.0</TargetFrameworks></PropertyGroup></Project>' > src/AppTemplate.Core/AppTemplate.Core.csproj.user

         - name: Run unit tests
           run: dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj -c Release
   ```

   If your test project targets another version than `net11.0`, write that one. If `AppTemplate.Core` references other projects
   with platforms of their own, write the same file next to each of them.

2. The job runs all the tests in `AppTemplate.Core.Tests`, so your own ones now run on Windows and macOS for the first time too.
   One that fails there expects something of Linux, such as `/` in a path, or has found a real bug.

3. If the branch rules of your repository name the checks that have to pass, add `test-platforms (windows-2025)`, and with a
   desktop head also `test-platforms (macos-26)`. A patch can't do that. Don't add the macOS one without a desktop head: that
   check never runs then, and GitHub blocks every pull request that waits for it. For the same reason, add neither in a private
   repository, where they don't run on pull requests.

## Verify

Run the **CI** workflow by hand, or open a pull request in a public repository, and look at the output of **Run unit tests**:

- **With a desktop head,** the skipped tests say `Test is only supported on OSX` on Windows, and
  `Test is only supported on Windows` on macOS. No test of the token storage is skipped on both.
- **Without one,** there's only the Windows job, and it skips no test of the token storage.
