#Requires -RunAsAdministrator
<#
.SYNOPSIS
  Installs (or updates) the SubtitleUtf8Fixer Windows service and tray app.
  Run from an elevated PowerShell:  .\scripts\install.ps1
.PARAMETER Folders
  Folders to watch, used only on a first install (when there are no settings yet). Later, folders are
  managed in the tray app. Example: .\scripts\install.ps1 -Folders 'D:\Movies','D:\TV Shows'
.PARAMETER InstallDir
  Where the programs are copied. Default: C:\Program Files\SubtitleUtf8Fixer
#>
param(
    [string[]]$Folders = @(),
    [string]$InstallDir = "$env:ProgramFiles\SubtitleUtf8Fixer"
)
$ErrorActionPreference = 'Stop'
$serviceName = 'SubtitleUtf8Fixer'
$root = Split-Path $PSScriptRoot -Parent
$publish = Join-Path $root 'publish'

Write-Host 'Building...' -ForegroundColor Cyan
& (Join-Path $PSScriptRoot 'publish.ps1')

# Stop what is running so files can be replaced.
Get-Process 'SubtitleUtf8Fixer.Tray' -ErrorAction SilentlyContinue | Stop-Process -Force
$existing = Get-Service $serviceName -ErrorAction SilentlyContinue
if ($existing -and $existing.Status -ne 'Stopped') {
    Write-Host 'Stopping the service...' -ForegroundColor Cyan
    Stop-Service $serviceName -Force
    $existing.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
}

Write-Host "Copying files to $InstallDir..." -ForegroundColor Cyan
foreach ($p in @('Service', 'Tray')) {
    $target = Join-Path $InstallDir $p
    robocopy (Join-Path $publish $p) $target /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copy to $target failed (robocopy exit code $LASTEXITCODE)" }
}
# First install only: seed the watched folders. Existing settings are never overwritten.
$dataDir = Join-Path $env:ProgramData 'SubtitleUtf8Fixer'
$settingsFile = Join-Path $dataDir 'settings.json'
if (-not (Test-Path $settingsFile) -and $Folders.Count -gt 0) {
    foreach ($f in $Folders) { if (-not (Test-Path $f -PathType Container)) { throw "Folder not found: $f" } }
    New-Item -ItemType Directory -Force $dataDir | Out-Null
    $settings = [ordered]@{
        folders             = @($Folders | ForEach-Object { [ordered]@{ path = (Resolve-Path $_).Path.TrimEnd('\'); enabled = $true } })
        stabilitySeconds    = 5
        periodicRescanHours = 6
    }
    $settings | ConvertTo-Json -Depth 4 | Set-Content -Path $settingsFile -Encoding utf8
    Write-Host "Watching: $($Folders -join ', ')" -ForegroundColor Cyan
}

$serviceExe = Join-Path $InstallDir 'Service\SubtitleUtf8Fixer.Service.exe'
$trayExe = Join-Path $InstallDir 'Tray\SubtitleUtf8Fixer.Tray.exe'

if (-not $existing) {
    Write-Host 'Registering the service...' -ForegroundColor Cyan
    sc.exe create $serviceName binPath= "`"$serviceExe`"" start= delayed-auto DisplayName= 'Subtitle UTF-8 Fixer' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "sc.exe create failed ($LASTEXITCODE)" }
}
sc.exe description $serviceName 'Watches folders for new subtitle files and adds a UTF-8 copy with a language code next to each one.' | Out-Null
sc.exe failure $serviceName reset= 86400 actions= restart/60000/restart/60000/restart/300000 | Out-Null

Write-Host 'Starting the service...' -ForegroundColor Cyan
Start-Service $serviceName

# Tray: start at sign-in for this user, and start it now without admin rights.
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'SubtitleUtf8Fixer.Tray' -Value "`"$trayExe`""
Start-Process explorer.exe -ArgumentList "`"$trayExe`""

Write-Host ''
Write-Host 'Installed.' -ForegroundColor Green
Write-Host "  Service : $serviceName ($((Get-Service $serviceName).Status))"
Write-Host "  Settings: $env:ProgramData\SubtitleUtf8Fixer\settings.json"
Write-Host "  Logs    : $env:ProgramData\SubtitleUtf8Fixer\logs"
if (-not (Test-Path $settingsFile) -or ((Get-Content $settingsFile -Raw | ConvertFrom-Json).folders.Count -eq 0)) {
    Write-Host ''
    Write-Host 'No folders are watched yet: click the tray icon and add them under "Watched folders".' -ForegroundColor Yellow
}
