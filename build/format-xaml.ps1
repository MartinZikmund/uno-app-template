#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Formats the app's XAML files with XAML Styler. With -Check, it only says which ones need it.
.DESCRIPTION
    Leaves out bin and obj. Builds put copies of the XAML files there, and the styler itself can't skip a folder.
    See docs/xaml-styler.md.
#>
[CmdletBinding()]
param([switch] $Check)

$ErrorActionPreference = 'Stop'
$copies = "$(Split-Path $PSScriptRoot)/artifacts/xaml"
Push-Location (Split-Path $PSScriptRoot)
try {
    $files = Get-ChildItem src -Recurse -File -Filter *.xaml | Resolve-Path -Relative | Where-Object { $_ -notmatch '[\\/](bin|obj)[\\/]' }
    $options = @('-c', "$PWD/Settings.XamlStyler", '-f', ($files -join ','))
    dotnet tool restore | Out-Null
    if ($Check) {
        # The styler rejects every file whose line endings aren't the system's, so it gets copies that have those.
        foreach ($file in $files) {
            $text = (Get-Content $file -Raw) -replace '\r?\n', [Environment]::NewLine
            New-Item "$copies/$file" -Value $text -Force | Out-Null
        }
        Set-Location $copies
        $options += '--passive'
    }

    dotnet xstyler @options
    exit $LASTEXITCODE
}
finally {
    Pop-Location
    Remove-Item $copies -Recurse -Force -ErrorAction Ignore
}
