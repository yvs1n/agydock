# Security

## Reporting a problem

Please report security problems privately, using **Report a vulnerability** on the repo's
[Security tab](https://github.com/yvs1n/agydock/security), not in a public issue. Only the latest
release gets fixes.

## Checking a download

Each release is built and published by GitHub Actions from its tag, and its files can't be changed
afterwards. To confirm that the exe you downloaded came from that build (with the
[GitHub CLI](https://cli.github.com)):

```powershell
gh attestation verify AgyDock.exe --repo yvs1n/agydock
```

To compare its checksum with the one in the release notes:

```powershell
Get-FileHash AgyDock.exe -Algorithm SHA256
```

You can also skip the download and build it yourself. It needs no SDK or packages, just the compiler
that comes with Windows, so all the code that runs is in this repo. See the
[README](README.md#build-it-yourself).

## What it does on your PC

It runs as you and never asks for administrator rights. It:

- Copies itself to `%LOCALAPPDATA%\AgyDock` and adds a startup entry and a Start menu entry, for your
  user only.
- Optionally adds its hooks to `~/.gemini/config/hooks.json`, after keeping a backup of that file. It only ever
  changes its own hooks.
- Uses a keyboard hook to catch the Copilot key or custom shortcut, and communicates with the Antigravity app.
- Uses the microphone while quick voice is listening.

**Settings → Uninstall** removes all of this.
