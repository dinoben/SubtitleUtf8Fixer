#Requires -RunAsAdministrator
<#
.SYNOPSIS
  Removes the SubtitleUtf8Fixer service and tray app. Fixed subtitle copies are left in place.
.PARAMETER RemoveData
  Also delete settings and logs in C:\ProgramData\SubtitleUtf8Fixer.
#>
param(
    [string]$InstallDir = "$env:ProgramFiles\SubtitleUtf8Fixer",
    [switch]$RemoveData
)
$ErrorActionPreference = 'Stop'
$serviceName = 'SubtitleUtf8Fixer'

Get-Process 'SubtitleUtf8Fixer.Tray' -ErrorAction SilentlyContinue | Stop-Process -Force
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'SubtitleUtf8Fixer.Tray' -ErrorAction SilentlyContinue

$svc = Get-Service $serviceName -ErrorAction SilentlyContinue
if ($svc) {
    if ($svc.Status -ne 'Stopped') {
        Stop-Service $serviceName -Force
        $svc.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
    }
    sc.exe delete $serviceName | Out-Null
}

if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
if ($RemoveData) { Remove-Item "$env:ProgramData\SubtitleUtf8Fixer" -Recurse -Force -ErrorAction SilentlyContinue }

Write-Host 'Uninstalled.' -ForegroundColor Green
