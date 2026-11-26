# AgyDock guide

A native Windows companion for Google Antigravity (`Antigravity.exe` and the `agy` CLI). A
notch on the edge of your screen shows what your sessions are doing, lets you answer permission
requests and questions, and lets you talk or type to Antigravity from anywhere.

It's a single, small exe with no dependencies. It runs entirely on your PC.

## Features

- **Live sessions.** See every running Antigravity session, in the app or a terminal, and jump to
  any of them with a click.
- **Ask about your sessions.** Ask by voice what a session is doing, its task list, its model, or
  whether a finished one got done, without interrupting anything.
- **Permission requests.** Allow or deny from the notch while you're away from the chat.
- **Antigravity's questions.** The question and its buttons appear on the notch.
- **Quick voice.** Push to talk to Antigravity without opening it, with answers read aloud in a natural
  voice. Speech recognition and the reading voice can both run on your PC.
- **Quick typing.** Double-press the shortcut for a small text box, and keep chatting there.
- **Open in Antigravity.** Move a voice or typed chat into the Antigravity app to read it or continue, or set your shortcut to start a new chat directly in Antigravity.
- **Dual mascots (Antigravity & Zero-G Astronaut).** Switch between the official-color Antigravity Arch mascot and the classic Astronaut explorer in **Settings → Notch**, reacting across 11 states.
- **Fits your screen.** Four styles, any edge of any display, and separate sizes for collapsed and
  open.

## Build from source

No SDK or Visual Studio is needed. It compiles with the C# compiler that ships with Windows (.NET
Framework 4.x).

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1     # -> bin\AgyDock.exe
powershell -ExecutionPolicy Bypass -File .\install.ps1   # build, then run it (installs/updates)
```

## How it works

| Folder | What's in it |
| --- | --- |
| `src/App` | Start-up and command-line modes, the Controller that ties everything together (`Controller.*.cs`), self-install, shortcuts, the tray icon, and shared helpers. |
| `src/Antigravity` | Talking to Antigravity: the hook pipe and installer, watching the app's window, CDP bridge, sending prompts and answers, starting voice and new projects. |
| `src/Sessions` | Finding sessions and what they're doing: SQLite conversation summaries, hook events, transcripts and digests. |
| `src/Voice` | Quick voice (`QuickVoice.*.cs`: listening, the background `agy` session, answers, speaking, instructions), speech recognition, and the reading voices. |
| `src/Notch` | The notch window (`NotchWindow.*.cs`: rendering, chat, cards, lists), its state, the Antigravity & Astronaut mascots, and the theme. |
| `src/SettingsUi` | The settings, their window (`SettingsWindow.*.cs`), and its colors. |
| `tests` | The automated tests. |
| `tools` | The screenshot tool and the release notes script. |
