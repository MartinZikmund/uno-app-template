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
$root = Split-Path $PSScriptRoot
$copies = "$root/artifacts/xaml"
Push-Location $root
try {
    $files = Get-ChildItem src -Recurse -File -Filter *.xaml | Resolve-Path -Relative | Where-Object { $_ -notmatch '[\\/](bin|obj)[\\/]' }
    $options = @('-c', "$root/Settings.XamlStyler", '-f', ($files -join ','))
    if ($Check) { $options += '--passive' }
    dotnet tool restore | Out-Null

    # The styler only accepts and writes the system's line endings. So it gets copies, and every file keeps its own.
    # The casts are for empty files: Get-Content returns nothing for those.
    $before = @{}
    foreach ($file in $files) {
        $before[$file] = [string](Get-Content $file -Raw) -replace '\r?\n', [Environment]::NewLine
        New-Item "$copies/$file" -Value $before[$file] -Force | Out-Null
    }
    Set-Location $copies
    dotnet xstyler @options
    $result = $LASTEXITCODE
    Set-Location $root
    if ($Check) { exit $result }

    foreach ($file in $files) {
        $after = [string](Get-Content "$copies/$file" -Raw)
        if ($after -ceq $before[$file]) { continue }
        $ending = [string](Get-Content $file -Raw) -match '\r\n' ? "`r`n" : "`n"
        $encoding = (Get-Content $file -AsByteStream -TotalCount 1) -eq 0xEF ? 'utf8BOM' : 'utf8'
        Set-Content $file ($after -replace '\r?\n', $ending) -NoNewline -Encoding $encoding
    }
    exit $result
}
finally {
    Pop-Location
    Remove-Item $copies -Recurse -Force -ErrorAction Ignore
}
