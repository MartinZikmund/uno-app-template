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
Push-Location (Split-Path $PSScriptRoot)
try {
    $files = Get-ChildItem src -Recurse -File -Filter *.xaml | Resolve-Path -Relative | Where-Object { $_ -notmatch '[\\/](bin|obj)[\\/]' }
    $options = @('-c', 'Settings.XamlStyler', '-f', ($files -join ','))
    if ($Check) { $options += '--passive' }

    dotnet tool restore | Out-Null
    dotnet xstyler @options
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
