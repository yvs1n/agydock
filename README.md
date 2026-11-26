# AgyDock

[![Latest release](https://img.shields.io/github/v/release/yvs1n/agydock)](https://github.com/yvs1n/agydock/releases/latest)
[![License: MIT](https://img.shields.io/github/license/yvs1n/agydock)](LICENSE)
![Windows 10 and 11](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4)

**Press the Copilot key and talk to Antigravity, from any app.**

AgyDock turns your keyboard's Copilot key into an Antigravity key for Windows. Hold it, ask out loud, and
let go. The answer is read aloud and appears in a small notch at the edge of your screen, without opening
a window. No Copilot key? [Use any shortcut you like](#no-copilot-key-use-your-own-shortcut).

![Quick voice answering a question about the weather, with a card](docs/screenshots/quick-weather.png)

> AgyDock is an independent community project. It isn't made, endorsed, or supported by Google.
> "Antigravity" and "Gemini" are trademarks of Google LLC.

## How the key works

| Do this | What happens |
| --- | --- |
| **Hold** the key, speak, let go | Your question goes to Antigravity and the answer is read aloud |
| **Press** the key once, then speak | Same thing, without holding it. It sends when you stop talking |
| **Press** it during an answer | Cuts the answer off so you can ask something else |
| **Double-press** it | Opens a small box to type in instead |
| Press **Esc** | Cancels |

## No Copilot key? Use your own shortcut

If your keyboard doesn't have a Copilot key, it takes about 30 seconds to pick another shortcut:

1. Right-click the AgyDock icon in the system tray and choose **Settings**. They also open by
   themselves the first time you run it.
2. Click **Shortcut** on the left.
3. Set **Start talking to Antigravity with** to **My own shortcut**.
4. Click **Record** and press the keys you want. It starts as `Ctrl+Shift+Space`, so if that suits
   you, skip this step.
5. Click **Save**.

Your shortcut works right away, and everything in the table above works the same with it.

- **Which keys work:** use Ctrl, Alt, Shift or Win plus another key, or a function key such as `F9` by
  itself.
- **If you see a message that it's already used by another app,** pick a different combination.

## What else it does

The notch also keeps an eye on your Antigravity sessions, so you can leave them running and get on with
something else.

![The notch showing a session at work, with a list of the other sessions](docs/screenshots/sessions.png)

- **See your sessions at a glance.** Each session in the Antigravity app or `agy` CLI shows its progress
  and working time. Hover to list them all, and click one to jump straight to that conversation.
- **Answer permission requests from the notch.** When an Antigravity session wants to run something
  while you're elsewhere, you see the full command and choose Allow or Deny.
- **Answer Antigravity's questions.** When a session ends on a question, its buttons appear on the
  notch, and clicking one responds inside Antigravity.
- **Ask about your sessions.** Ask by voice what one is doing, open a specific conversation, draft or
  send a message in a chat, or ask whether it finished without interrupting it.
- **Start a new project by asking.** Antigravity suggests a name, model and first prompt, and nothing
  starts until you press Allow.

## Mascots & styles

Switch between the official-color **Antigravity** arch mascot and the classic **Zero-G Astronaut**
in **Settings → Notch**, and customize the notch style, size, screen edge, and display.

![Notch settings and mascot switcher](docs/screenshots/settings-notch.png)

<details>
<summary>All 11 mascot reactions — Antigravity & Astronaut</summary>

![Antigravity mascot animated reactions](docs/screenshots/mascot-moods-antigravity.gif)

![Antigravity mascot reactions](docs/screenshots/mascot-moods-antigravity.png)

![Zero-G Astronaut mascot reactions](docs/screenshots/mascot-moods-astronaut.png)

</details>

## Get started

**You need** Windows 10 or 11 and [Google Antigravity](https://antigravity.google) (`Antigravity.exe` and
the `agy` CLI), signed in. Quick voice runs through `agy`, and the notch watches both desktop and CLI
sessions.

1. Download or build `AgyDock.exe`. There's nothing else to install.
2. Run it. Windows SmartScreen may warn on an unsigned exe; choose **More info**, then **Run anyway**,
   or build it from source below.
3. The settings open. If your keyboard has no Copilot key,
   [choose your own shortcut](#no-copilot-key-use-your-own-shortcut) now.
4. Restart any Antigravity sessions that are already open, so they start reporting to the notch.

To try it, hold the Copilot key or your shortcut and ask, "What's the capital of Japan?"

## Good to know

**The notch isn't always there.** By default it shows when something's going on, and hides while
you're looking at Antigravity or using a fullscreen app. You can change this in **Settings → When it
shows**. If you can't find it, look for the icon in the system tray.

**Open the settings** by right-clicking the tray icon, or by running the exe again.

**Quick voice uses your own Antigravity (`agy`).** Tools that only look things up run without asking,
and anything that acts asks you on the notch first.

**Make it yours.** There are two mascots (Antigravity and Astronaut), four notch styles (classic,
compact, a thin line and a dot), four sizes, and any screen edge on any display. You can also pick
other voices and speech engines, including ElevenLabs with your own key.

## What it does to your PC

- **Installs for your user only.** It copies itself to `%LOCALAPPDATA%\AgyDock` and starts with Windows.
  It never asks for administrator rights.
- **Adds hooks to `~/.gemini/config/hooks.json`,** which is how sessions report to it. It backs the
  file up first, and only ever changes its own hooks.
- **Downloads speech and voice models on first run,** which then run locally on your PC. Until they
  finish, Windows' own speech and voices are used.
- **Updates itself from this repo's releases.** You can turn this off in **Settings → General**.

There's no account, server, or telemetry. [SECURITY.md](SECURITY.md) lists everything it connects to.

## Uninstall

Use **Settings → Uninstall AgyDock…**, or run `AgyDock.exe --uninstall`. This removes the app, its
downloads, its startup entry and its hooks. Your other hooks stay as they are.

## Build it yourself

You don't need an SDK or any packages, because it builds with the compiler that comes with Windows.

```powershell
git clone https://github.com/yvs1n/agydock
cd agydock
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

## Learn more

- [The guide](docs/guide.md): every feature, setting and voice, and how it works.
- [Contributing](CONTRIBUTING.md): building, testing and pull requests.
- [Changelog](CHANGELOG.md): what changed in each release.
- [MIT License](LICENSE).
