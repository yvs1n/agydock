# Builds AgyDock and runs it. The exe installs itself: it copies itself to
# %LOCALAPPDATA%\AgyDock, starts with Windows, installs the Antigravity hooks, and
# restarts any copy that is already running (so this is also how you update).
$ErrorActionPreference = 'Stop'

& (Join-Path $PSScriptRoot 'build.ps1')
Start-Process (Join-Path $PSScriptRoot 'bin\AgyDock.exe')
Write-Host 'AgyDock is installing itself and will start in a moment.'
