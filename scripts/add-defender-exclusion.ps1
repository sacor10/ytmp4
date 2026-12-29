# Adds Microsoft Defender exclusions for YtMp4 so it stops being quarantined.
# Run from an elevated PowerShell:  powershell -ExecutionPolicy Bypass -File add-defender-exclusion.ps1 [-AppDir C:\path\to\YtMp4]
param(
    [string]$AppDir = $PSScriptRoot  # the extracted YtMp4 folder (script ships next to YtMp4.exe)
)

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Run this script from an Administrator PowerShell."
}

$toolsDir = Join-Path $env:LOCALAPPDATA "YtMp4"
New-Item -ItemType Directory -Force -Path $toolsDir | Out-Null

foreach ($path in @($AppDir, $toolsDir)) {
    Add-MpPreference -ExclusionPath $path
    Write-Host "Excluded: $path" -ForegroundColor Green
}

# Restore anything Defender already quarantined from these folders.
Write-Host "If files were already removed, restore them under Windows Security > Protection history."
