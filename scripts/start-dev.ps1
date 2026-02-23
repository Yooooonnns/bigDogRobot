param(
    [switch]$KillExisting
)

$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
Set-Location $repoRoot

if ($KillExisting) {
    Get-Process -Name BigDog.App,BigDog.Gateway -ErrorAction SilentlyContinue | Stop-Process -Force
}

$gatewayCommand = "Set-Location '$repoRoot'; dotnet run --project src/BigDog.Gateway --launch-profile http"
$appCommand = "Set-Location '$repoRoot'; dotnet run --project src/BigDog.App --launch-profile http"

Start-Process powershell -ArgumentList '-NoExit', '-Command', $gatewayCommand | Out-Null
Start-Process powershell -ArgumentList '-NoExit', '-Command', $appCommand | Out-Null

Write-Host "Started Gateway (http://localhost:5121) and App (http://localhost:5058) in new terminals."
Write-Host "Open: http://localhost:5058"
