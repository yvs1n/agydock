# Removes AgyDock: its Antigravity hooks (only its own), its startup entry, and
# %LOCALAPPDATA%\AgyDock. Same as Settings > Uninstall.
$exe = "$env:LOCALAPPDATA\AgyDock\AgyDock.exe"
if (-not (Test-Path $exe)) { $exe = Join-Path $PSScriptRoot 'bin\AgyDock.exe' }
if (-not (Test-Path $exe)) { Write-Host 'AgyDock is not installed.'; exit }
Start-Process $exe -ArgumentList '--uninstall' -Wait
