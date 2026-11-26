# Changelog

What changed in each release. New work goes under Unreleased, and that heading becomes the version
when it's released.

## Unreleased

## 0.1.0 - 2026-11-26

### App

- **AgyDock for Google Antigravity.** Native Windows companion notch for Google Antigravity (`Antigravity.exe`) and the `agy` CLI, styled with the Antigravity Design System (ADS 2.4).
- **Dual mascot switcher.** Official-color pixel **Antigravity Arch** mascot (matching logo proportions) and **Zero-G Astronaut** companion, switchable live in **Settings → Notch**, header, and system tray.
- Direct SQLite session scanner (`~/.gemini/antigravity/conversation_summaries.db`), live `transcript.jsonl` tailing, window-title fallback tracking, and Chrome DevTools Protocol (CDP) / UI Automation bridge for switching or drafting in Antigravity chats.
- Single-key and key-combo custom shortcuts, updated `agy` Gemini model mappings, and full input isolation while hovering or typing inside the notch.

## 0.5.1 - 2026-11-05

### App

- Your own shortcut now has a **Record** button. Click it and press the keys, and you see them as you
  hold them. Esc cancels.

## 0.5.0 - 2026-11-05

### App

- A new install now starts quick voice from the shortcut, with Whisper's 60 MB model and the natural
  voice Bruno. They download by themselves on first run, about 160 MB. Existing installs keep their
  settings.
- Automatic updates now refuse a release that has no checksum.
- The exe's Properties now show its author and license.

### Project

- Releases can be verified: each one records that GitHub Actions built it from its tag, using
  `gh attestation verify`.
- Workflows pin their actions to exact commits and only get the permissions they need.
- Added `SECURITY.md`, CodeQL scanning and Dependabot for the workflows' actions.
