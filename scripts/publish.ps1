<#
.SYNOPSIS
  Builds release binaries of the service and the tray app into .\publish.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'publish'

if (Test-Path $out) { Remove-Item $out -Recurse -Force }

foreach ($p in @('Service', 'Tray')) {
    $proj = Join-Path $root "src\SubtitleUtf8Fixer.$p\SubtitleUtf8Fixer.$p.csproj"
    dotnet publish $proj -c Release -r win-x64 --self-contained false -o (Join-Path $out $p)
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $p" }
}
Write-Host "Published to $out" -ForegroundColor Green
