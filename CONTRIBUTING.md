# Contributing to AgyDock

For security problems, see [SECURITY.md](SECURITY.md).

Thanks for helping out. Bug reports, fixes, and ideas are all welcome.

## Reporting a bug

Open an issue with:

- What you did, what you expected, and what happened.
- Your Windows version, and whether it was a session in the Antigravity app or a terminal.
- The relevant lines of `%LOCALAPPDATA%\AgyDock\AgyDock.log`. Check them for anything
  private first, such as project names or paths.

For a security problem, please don't open a public issue. Use
[a private report](https://github.com/yvs1n/agydock/security/advisories/new) instead.

## Setting up

You need Windows 10 or 11, and nothing else: the build uses the C# compiler that ships with Windows.

```powershell
git clone https://github.com/yvs1n/agydock.git
cd agydock
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

That produces `bin\AgyDock.exe`.

## Running your build

| Command | Use it for |
| --- | --- |
| `bin\AgyDock.exe --here` | Running your build without installing it. Only one copy runs at a time, so quit the installed one first (tray icon → Quit). |
| `bin\AgyDock.exe --demo` | Going through the notch's states without Antigravity. `--demo quick` and `--demo cards` show parts of it. |
| `install.ps1` | Building and installing, replacing the installed copy. |

## Code guidelines

- **C# 5 only.** The Windows compiler stops there, so no `$"..."`, `?.`, `nameof`, or expression
  bodies. The build tells you if you slip.
- **No dependencies.** The project is one exe, with no NuGet packages and no project file. New files
  anywhere in `src/` are picked up by the build. If you add a framework reference, add it to `build.ps1`.
- **The UI is built in code.** There's no XAML. Colors and fonts are in `src/Notch/Theme.cs`.
- **Keep PowerShell scripts ASCII.** Windows PowerShell 5.1 misreads other characters in them.
- **Follow the code around you.** Short comments that say why, and small focused methods.
- **Never log secrets.** That covers API keys and the contents of chats.
- **Be careful with the user's files.** `~/.gemini/config/hooks.json` belongs to the user, so only touch
  AgyDock's own hooks. Anything downloaded has to be checked against a pinned SHA-256.

The file table in the [guide](docs/guide.md#how-it-works) shows where things are.

## Testing

Run the tests, which also run on every push:

```powershell
.\build.ps1 -Test
.\build.ps1 -Test -Only Json,Settings   # only tests with these words in their names
```

A test is a public static method in a `*Tests` class in `tests`. Tests must not touch your real
`~/.gemini`, settings file or Antigravity app.

## License

By contributing, you agree that your contributions are licensed under the [MIT License](LICENSE).
