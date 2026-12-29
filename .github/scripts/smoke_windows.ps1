#Requires -Version 7
<#
.SYNOPSIS
    Uses the published Windows app the way a person would: opens Settings, changes the theme and restarts. Then it breaks a
    copy of the app and checks that a failed start tells the user and ends.

.DESCRIPTION
    A trimmed app can start fine and still break on the first list it shows or the first setting it saves, and no build
    step notices. CI runs this after packaging, and with -StartOnly for every pull request; you can run it too. See
    docs/windows-packaging.md.

    Everything is found by AutomationId, so the app's language doesn't matter. If you change the app's pages on purpose,
    pass the new ids. An empty id skips that part.

    It removes the app when it's done, together with its settings.

.EXAMPLE
    ./.github/scripts/smoke_windows.ps1 -Layout <publish folder> -Manifest <final AppxManifest.xml> -Output smoke
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Layout,
    [Parameter(Mandatory)] [string] $Manifest,

    # Gets the screenshots, and the app's log when something fails.
    [Parameter(Mandatory)] [string] $Output,

    # Stops once Settings is open. The rest is about trimming, which a plain build doesn't do.
    [switch] $StartOnly,

    # Opened one after another before Settings, such as the navigation items of the pages that show lists.
    [string[]] $Open = @(),

    [string] $SettingsItem = 'SettingsItem',
    [string] $ThemeBox = 'ThemeComboBox',

    # Errors in the app's log that are fine here, as a regular expression, such as those of a service CI can't reach.
    [string] $IgnoreErrors = '',

    # Passed on to the app.
    [string[]] $AppArguments = @(),

    # Missing from the copy that has to fail. The app must need it for starting, but not before OnLaunched.
    [string] $BreakStart = 'Uno.Extensions.Hosting.WinUI.dll'
)

$ErrorActionPreference = 'Stop'

function Install-WindowsAppRuntime([xml] $AppManifest) {
    # The package is framework-dependent and a CI runner has no Windows App Runtime: install the one this build restored,
    # the way the Store would. A same-named runtime older than MinVersion would not satisfy the dependency.
    $architecture = $AppManifest.Package.Identity.ProcessorArchitecture
    $runtime = $AppManifest.Package.Dependencies.ChildNodes |
        Where-Object { $_.LocalName -eq 'PackageDependency' -and $_.Name -like 'Microsoft.WindowsAppRuntime.*' }
    if (-not $runtime -or (Get-AppxPackage -Name $runtime.Name |
            Where-Object { $_.Architecture -eq $architecture -and [version]$_.Version -ge [version]$runtime.MinVersion })) {
        return
    }

    # WinAppSDK 2.x ships the runtime in its own package. Pick the newest one that satisfies MinVersion.
    $packages = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $msix = Get-ChildItem (Join-Path $packages 'microsoft.windowsappsdk.runtime') -Recurse -Filter "$($runtime.Name).msix" |
        Where-Object FullName -like "*win10-$architecture*" |
        ForEach-Object {
            $zip = [IO.Compression.ZipFile]::OpenRead($_.FullName)
            try {
                $reader = [IO.StreamReader]::new($zip.GetEntry('AppxManifest.xml').Open())
                [pscustomobject]@{ Path = $_.FullName; Version = [version]([xml]$reader.ReadToEnd()).Package.Identity.Version }
            }
            finally { $zip.Dispose() }
        } |
        Where-Object Version -ge ([version]$runtime.MinVersion) | Sort-Object Version | Select-Object -Last 1
    if (-not $msix) { throw "no $($runtime.Name).msix >= $($runtime.MinVersion) in $packages" }
    Add-AppxPackage -Path $msix.Path
}

function Start-Step([string] $Name) {
    $script:step = $Name
    Write-Host "[$([int]$clock.Elapsed.TotalSeconds) s] $Name"
}

function Start-App([string] $From = $Layout) {
    $passOn = $AppArguments ? @('--') + $AppArguments : @()
    $run = winapp run $From --manifest $Manifest --detach --json @passOn | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or -not $run.ProcessId) { throw "winapp run failed ($LASTEXITCODE)" }
    $script:family = ($run.AUMID -split '!')[0]
    $script:app = Get-Process -Id $run.ProcessId -ErrorAction SilentlyContinue
    if (-not $app) { throw 'the app exited right after it started' }
    $null = $app.Handle # Keeps the exit code readable once the app is gone.
}

function Stop-App {
    Stop-Process -InputObject $app -Force -ErrorAction SilentlyContinue
    $null = $app.WaitForExit(5000)
}

# Closes the app as its user would. Errors and crashes count here too, because that's when apps save things.
function Close-App {
    $asked = $app.CloseMainWindow()
    # An app that crashed has no window any more, but stays while Windows writes the crash report.
    if (-not $app.WaitForExit(10000) -and -not (Get-AppWindow)) { $null = $app.WaitForExit(30000) }

    $forced = -not $app.HasExited
    if (-not $forced -and $app.ExitCode -ne 0) { throw Get-ExitReason }
    if ($forced -or -not $asked) {
        # Not a failure, because an app may ask whether to save, or stay in the tray.
        $problem = $asked ? 'the app was still running after it was asked to close' : 'the app had no window that could be closed'
        Write-Host "::warning title=Smoke test::$step`: $problem$($forced ? ', so it was ended by force' : '')"
    }
    if ($forced) { Stop-App }
    Assert-NothingLogged
}

function Get-AppWindow {
    (winapp ui inspect -a $app.Id --depth 3 --json 2>$null | ConvertFrom-Json -ErrorAction SilentlyContinue).windows
}

# Not winapp's `wait-for --type Window`: it only looks inside the window, and what it finds there depends on the layout.
function Wait-AppWindow {
    $limit = $clock.Elapsed.TotalSeconds + 60
    while (-not (Get-AppWindow)) {
        if ($app.WaitForExit(500)) { Assert-Healthy }
        if ($clock.Elapsed.TotalSeconds -gt $limit) { throw 'the app showed no window within 60 s' }
    }
}

# An app that can't start says so in a message box, see docs/startup-failure.md. #32770 is the class Windows gives those.
function Get-Message($Window) {
    $box = $Window.elements | Where-Object className -eq '#32770' | Select-Object -First 1
    if ($box) { ($box.children | Where-Object type -eq 'Text').name -replace '\s+', ' ' }
}

# A crashed app lingers for seconds while Windows writes the crash report, but it has no window any more. So let the app
# settle, then ask for its windows. An app can also carry on after an error, so this reads its log too.
function Assert-Healthy {
    if (-not $app.WaitForExit(1500)) {
        $window = Get-AppWindow
        if ($window) {
            $message = Get-Message $window
            if ($message) { throw "the app shows a message: $message" }
            Assert-NothingLogged
            return
        }
        if (-not $app.WaitForExit(30000)) { throw 'the app has no window any more, but is still running' }
    }
    throw Get-ExitReason
}

function Get-ExitReason {
    $logged = Get-LoggedError
    ('the app exited with code 0x{0:X8}' -f $app.ExitCode) + ($logged ? ": $logged" : '')
}

function Get-AppLog { Get-ChildItem "$env:LOCALAPPDATA/Packages/$family/LocalState/Logs" -Filter *.log -ErrorAction SilentlyContinue }

# The first error since this script started. There is none when the app writes no log file.
function Get-LoggedError {
    Get-AppLog | Get-Content | Where-Object {
        $_ -match '^(\S+ \S+ \S+) \[(ERR|FTL)\] ' -and [datetimeoffset]$Matches[1] -ge $started -and
            (-not $IgnoreErrors -or $_ -notmatch $IgnoreErrors)
    } | Select-Object -First 1
}

function Assert-NothingLogged {
    $logged = Get-LoggedError
    if ($logged) { throw "the app logged an error: $logged. If it's fine, pass -IgnoreErrors with a part of it, $where" }
}

# $Problem is what to say when it fails: a text, or a script block that builds one from what the app shows by then.
function Invoke-Ui([string[]] $Arguments, $Problem) {
    $result = winapp ui @Arguments -a $app.Id --json 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) {
        Assert-Healthy
        Write-Host "winapp ui $Arguments`: $($result.Trim())"
        throw ($Problem -is [scriptblock] ? (& $Problem) : $Problem)
    }
    $result | ConvertFrom-Json
}

function Open-Item([string] $Id, [string] $Hint) {
    $null = Invoke-Ui 'wait-for', $Id, '--timeout', 30000 "nothing with the AutomationId '$Id' appeared. $Hint"
    $null = Invoke-Ui 'invoke', $Id {
        # If the page throws, UI Automation keeps the reason to itself. After a real click the app gets it and logs it.
        # That takes a new start, because the item is selected by now.
        Stop-App
        Start-App
        Wait-AppWindow
        $null = winapp ui wait-for $Id --timeout 30000 -a $app.Id --json 2>&1
        $null = winapp ui click $Id -a $app.Id --json 2>&1
        Assert-Healthy
        "'$Id' could not be opened. The page behind it may throw an exception"
    }
    Assert-Healthy
}

function Open-Settings {
    Open-Item $SettingsItem "If the app opens Settings another way now, pass that AutomationId as -SettingsItem, or '' to skip Settings, $where"
}

# An open drop-down shows up twice under its AutomationId, so the steps use the selector winapp returns for it.
function Find-ThemeBox {
    (Invoke-Ui 'wait-for', $ThemeBox, '--timeout', 15000 ("nothing with the AutomationId '$ThemeBox' appeared. If the app " +
        "has no theme setting there any more, pass its new AutomationId as -ThemeBox, or '' to skip the theme, $where")).element.selector
}

# winapp's wait-for accepts one match only, so this searches until the drop-down has its items. It looks for them by class,
# because the drop-down is a window of its own, and where that puts them in the tree differs between machines.
function Find-ThemeChoice([string] $Current) {
    foreach ($attempt in 1..20) {
        $result = winapp ui search --class-name ComboBoxItem -a $app.Id --json 2>&1 | Out-String
        if ($LASTEXITCODE -eq 0) { break }
        Start-Sleep -Milliseconds 250
    }
    if ($LASTEXITCODE -ne 0) {
        Assert-Healthy
        Write-Host "winapp ui search: $($result.Trim())"
        throw "'$ThemeBox' opened, but its choices can't be found"
    }
    $choice = ($result | ConvertFrom-Json).matches | Where-Object name -ne $Current | Select-Object -Last 1
    if (-not $choice) { throw "'$ThemeBox' offers nothing but '$Current'" }
    $choice
}

function Get-Theme([string] $Box) { (Invoke-Ui 'get-value', $Box "'$ThemeBox' has no value").text }

function Assert-Theme([string] $Box, [string] $Theme, [string] $Complaint) {
    $null = Invoke-Ui 'wait-for', $Box, '--value', $Theme, '--timeout', 5000 { "$Complaint '$(Get-Theme $Box)'" }
}

function Assert-FailedStart {
    $file = Join-Path $Layout $BreakStart
    if (-not (Test-Path $file)) { throw "the app has no $BreakStart. Pass another file it needs as -BreakStart, or '' to skip this, $where" }
    Copy-Item $Layout $broken -Recurse
    Remove-Item (Join-Path $broken $BreakStart)
    Start-App $broken
    Wait-AppWindow
    $message = Get-Message (Get-AppWindow)
    if (-not $message) { throw "the app shows no message, or starts without $BreakStart. If it does, pass a file it needs as -BreakStart $where" }
    Write-Host "The app says: $message"
    $null = $app.CloseMainWindow()
    # Windows writes the crash report before the process is gone.
    if (-not $app.WaitForExit(60000)) { throw 'the app could not start, and is still running after its message was closed' }
}

function Save-Screenshot([string] $Name) {
    winapp ui screenshot -a $app.Id --output (Join-Path $Output "$Name.png") | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host '::warning::smoke screenshot failed' }
}

function Save-Diagnostics {
    if ($app -and $app.HasExited) {
        # Windows writes the crash into the event log a moment later.
        foreach ($attempt in 1..10) {
            $events = Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = $started } -ErrorAction SilentlyContinue |
                Where-Object { $_.ProviderName -in 'Application Error', '.NET Runtime' -and $_.Message -like "*$executable*" } |
                Select-Object -First 2
            if ($events) { break }
            Start-Sleep -Milliseconds 500
        }
        $events | ForEach-Object { Write-Host $_.Message }
    }
    elseif ($app) {
        Save-Screenshot 'failure'
        winapp ui inspect -a $app.Id --depth 20 2>&1 | Out-String | ForEach-Object { $_ -replace '\e\[[\d;]*m' } |
            Set-Content (Join-Path $Output 'failure-elements.txt')
    }

    if ($family) {
        Get-AppLog | ForEach-Object {
            Copy-Item $_ $Output
            Write-Host "The end of the app's $($_.Name):"
            Get-Content $_ -Tail 40 | Write-Host
        }
    }
}

$where = "where .github/workflows/$($StartOnly ? 'ci' : '_build-windows').yml runs smoke_windows.ps1."
$clock = [Diagnostics.Stopwatch]::StartNew()
$started = Get-Date
$app = $family = $null
$broken = Join-Path ([IO.Path]::GetTempPath()) "smoke-broken-$PID"
$null = New-Item $Output -ItemType Directory -Force

try {
    Start-Step 'Install the Windows App Runtime'
    [xml]$appManifest = Get-Content $Manifest -Raw
    $executable = $appManifest.Package.Applications.Application.Executable
    Install-WindowsAppRuntime $appManifest

    Start-Step 'Start the app'
    Start-App
    Wait-AppWindow
    Assert-Healthy

    foreach ($id in $Open) {
        Start-Step "Open $id"
        Open-Item $id "If the app changed on purpose, update -Open $where"
    }

    if ($SettingsItem) {
        Start-Step 'Open Settings'
        Open-Settings
        if ($ThemeBox) { $box = Find-ThemeBox }
    }

    if ($SettingsItem -and $ThemeBox -and -not $StartOnly) {
        Start-Step 'Change the theme'
        $before = Get-Theme $box
        $null = Invoke-Ui 'invoke', $box, '--action', 'expand' "'$ThemeBox' did not open"
        $choice = Find-ThemeChoice $before
        $null = Invoke-Ui 'invoke', $choice.selector, '--action', 'select' "picking '$($choice.name)' failed inside the app"
        $null = Invoke-Ui 'invoke', $box, '--action', 'collapse' "'$ThemeBox' did not close"
        Assert-Theme $box $choice.name "picked '$($choice.name)', but the setting shows"
        Assert-Healthy
        Save-Screenshot 'theme'

        Start-Step 'Restart the app'
        Close-App
        Start-App

        Start-Step 'Check that the theme was kept'
        Open-Settings
        Assert-Theme (Find-ThemeBox) $choice.name "picked '$($choice.name)' before the restart, but it wasn't kept: the setting shows"
    }

    # What a page has started can fail a moment later. This gives it that moment.
    Assert-Healthy
    Save-Screenshot 'smoke'

    Start-Step 'Close the app'
    Close-App

    if ($BreakStart -and -not $StartOnly) {
        Start-Step 'Break the start'
        Assert-FailedStart
    }

    Start-Step 'Done'
}
catch {
    Write-Host "::error title=Smoke test::$step`: $($_.Exception.Message)"
    Save-Diagnostics
    exit 1
}
finally {
    if ($app -and -not $app.HasExited) { Stop-App }
    # --force: winapp run registers a staged copy of the layout, not the manifest's own folder
    if ($family) { winapp unregister --manifest $Manifest --force | Out-Null }
    Remove-Item $broken -Recurse -Force -ErrorAction SilentlyContinue
}

exit 0
