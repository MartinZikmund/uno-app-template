#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Checks the app before a merge: XAML formatting, tests and builds. See docs/local-check.md.
.DESCRIPTION
    Runs every check, even after one failed. Exit code: 0 = everything passed, 1 = something failed,
    2 = nothing failed, but something couldn't run on this computer.
.PARAMETER Full
    Also builds the app's other platforms, and publishes the trimmed Release version for Windows.
.PARAMETER Fix
    Formats the XAML files instead of only checking them. Without it, none of your files change.
#>
[CmdletBinding()]
param([switch] $Full, [switch] $Fix)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$app = 'src/AppTemplate/AppTemplate.csproj'
$logs = 'artifacts/check'
$failed = @()
$skipped = @()

# What a build says when its platform's tools aren't installed: a workload, wasm-tools, the Android SDK or its API level.
$notInstalled = 'NETSDK1147', 'UNOWA0001', 'XA5300', 'XA5207'

function Skip-Check([string] $name, [string] $reason) {
    Write-Host "$name ... skipped, $reason" -ForegroundColor Yellow
    $script:skipped += $name
}

function Invoke-Check([string] $name, [scriptblock] $command) {
    Write-Host "$name ... " -NoNewline
    $log = "$logs/$($name -replace '[^\w.-]+', '-').log"
    $watch = [Diagnostics.Stopwatch]::StartNew()
    & $command *> $log
    $time = "$([int]$watch.Elapsed.TotalSeconds) s"
    if ($LASTEXITCODE -eq 0) {
        Write-Host "ok, $time" -ForegroundColor Green
        return
    }

    # On CI, the test runner writes colors into the log. XAML Styler writes a file's result on the line after its name.
    $text = (Get-Content $log -Raw) -replace '\e\[[\d;]*m' -replace '(?m)^Checking: (.+?)\r?\n\s*(FAIL|Unhandled exception[^\r\n]*)', '$2: $1'
    if ($text -match 'No test projects were found') {
        Write-Host 'not a test project'
        return
    }

    $codes = [regex]::Matches($text, 'error ([A-Z]+\d+):') | ForEach-Object { $_.Groups[1].Value }
    if ($codes -and -not ($codes | Where-Object { $_ -notin $notInstalled })) {
        Write-Host "skipped, something isn't installed" -ForegroundColor Yellow
        $script:skipped += $name
    }
    else {
        Write-Host "FAILED, $time" -ForegroundColor Red
        $script:failed += $name
    }

    # Without the folder of the app, and the project that MSBuild adds to every line.
    $text = $text.Replace("$PWD$([IO.Path]::DirectorySeparatorChar)", '') -replace ' \[[^\[\]\r\n]+proj[^\[\]\r\n]*\]'
    $lines = @($text -split '\r?\n' | Where-Object { $_ })
    $problems = $lines -cmatch 'error [A-Z]+\d+:|^FAIL|^failed |^Unhandled exception' | Select-Object -Unique -First 10
    ($problems ?? ($lines | Select-Object -Last 10)) | ForEach-Object { Write-Host "    $_" }
    Write-Host "    Log: $log"
}

function Get-Frameworks([string] $project) {
    $json = dotnet msbuild $project -getProperty:TargetFramework -getProperty:TargetFrameworks
    if ($LASTEXITCODE -ne 0) { throw "MSBuild can't read ${project}: $json" }
    ($json | ConvertFrom-Json).Properties.PSObject.Properties.Value -split ';' | ForEach-Object Trim | Where-Object { $_ }
}

function Get-Options([string] $framework) {
    '-f', $framework
    if (-not $restored) { "-p:TargetFrameworks=$framework" }
}

$watch = [Diagnostics.Stopwatch]::StartNew()
$environment = $env:MSBUILDDISABLENODEREUSE, $env:DOTNET_CLI_UI_LANGUAGE
Push-Location (Split-Path $PSScriptRoot)
try {
    # Builds that share MSBuild's servers can block each other. The language is for the messages that Invoke-Check looks for.
    $env:MSBUILDDISABLENODEREUSE = '1'
    $env:DOTNET_CLI_UI_LANGUAGE = 'en'
    New-Item $logs -ItemType Directory -Force | Out-Null

    if (Test-Path Settings.XamlStyler) {
        Invoke-Check 'XAML formatting' { & build/format-xaml.ps1 -Check:(-not $Fix) }
    }

    # Restoring everything at once is the fastest, but needs the workload of every platform. Without one, each check
    # restores its own platform, so only that platform is skipped.
    dotnet restore src/AppTemplate.slnx *> "$logs/Restore.log"
    $restored = $LASTEXITCODE -eq 0

    $tests = Get-ChildItem tests -Recurse -Filter *.csproj -ErrorAction Ignore
    #if (false)
    # They take up to an hour.
    $tests = $tests | Where-Object Name -NotLike 'Template.*'
    Write-Host "Not checked: the template's own tests, see docs/template-authoring.md"
    #endif
    foreach ($project in $tests) {
        foreach ($framework in Get-Frameworks $project.FullName) {
            $options = Get-Options $framework
            Invoke-Check "Test $($project.BaseName)" { dotnet test $project.FullName @options }
        }
    }

    $platforms = @(Get-Frameworks $app)
    $quick = @($platforms -match '-(windows|desktop)')
    if (-not $quick) { $quick = @($platforms[0]) }

    foreach ($platform in $Full ? $platforms : $quick) {
        if ($platform -match '-windows' -and -not $IsWindows) {
            Skip-Check "Build $platform" 'it needs Windows'
            continue
        }
        if ($platform -match '-(ios|tvos)' -and $IsLinux) {
            Skip-Check "Build $platform" 'it needs a Mac or Windows'
            continue
        }

        $options = Get-Options $platform
        Invoke-Check "Build $platform" { dotnet build $app @options }
    }

    $windows = $platforms -match '-windows' | Select-Object -First 1
    if ($Full -and $windows -and $IsWindows) {
        # Like _build-windows.yml, in a folder of its own: it restores for one architecture only.
        Invoke-Check 'Publish trimmed Windows release' {
            dotnet publish $app -c Release -f $windows -r win-x64 -p:Platform=x64 "-p:TargetFrameworks=$windows" `
                -p:GenerateAppxPackageOnBuild=false -p:AppChannel=Prod --artifacts-path "$logs/release" "-p:PublishDir=$PWD/$logs/release/app/"
        }
    }
    elseif ($Full -and $windows) { Skip-Check 'Publish trimmed Windows release' 'it needs Windows' }
}
finally {
    Remove-Item "$logs/release" -Recurse -Force -ErrorAction Ignore
    Pop-Location
    $env:MSBUILDDISABLENODEREUSE, $env:DOTNET_CLI_UI_LANGUAGE = $environment
}

$time = "$([int]$watch.Elapsed.TotalSeconds) s"
$left = $Full ? @() : @($platforms | Where-Object { $_ -notin $quick })
if ($left) { Write-Host "Only built with -Full: $($left -join ', ')" }
if ($failed) {
    Write-Host "FAILED in ${time}: $($failed -join ', ')" -ForegroundColor Red
    exit 1
}
if ($skipped) {
    Write-Host "Nothing failed in $time, but some checks couldn't run here: $($skipped -join ', ')" -ForegroundColor Yellow
    exit 2
}
Write-Host "All $($Full ? 'full' : 'quick') checks passed in $time" -ForegroundColor Green
exit 0
