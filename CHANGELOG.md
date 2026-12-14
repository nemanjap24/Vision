# Changelog

## Unreleased

- **macOS app** (Apple Silicon, macOS 14 or later) with the same backgrounds, teleport effects, phone connection and languages as on Windows. It uses OBS Virtual Camera as its virtual camera.
- Code shared by both computer apps moved to `Vision.Core`.

## 2.1.0

- **Support link** - "Buy me a coffee" button (buycoffee.to) in the desktop Settings, plus a Support section in the README.
- **Installer** - language selection on start; updating no longer stops when Teams, Zoom or a browser is using the virtual camera (the file is replaced after a restart instead).

## 2.0.0

### Computer (Windows)

- **Computer cameras as a source** - built-in laptop cameras and USB webcams can be used alongside the phone.
- **13 teleport effects** named after their inspirations: Instant Transmission, Karasu Bunshin, Ranger Teleport (6 beam colors), Kawarimi no Jutsu, Kamui, BAMF!, Hiraishin no Jutsu, Sling Ring, Shunshin no Jutsu, Apparition, Mjölnir, Speed Force and Jack Out.
- **New interface** - custom window frame, side rail with Background, Teleport, Help and Settings panels, floating image bar (rotate left/right, mirror, reset).
- **Settings** - default mirroring per source, start with Windows, start minimized, remember last background and source, GPU/CPU for background removal.
- **11 languages** with instant switching: Polish, English, French, German, Spanish, Portuguese, Italian, Czech, Turkish, Japanese, Simplified Chinese.
- **Connection feedback** - green/red source dot in the status bar; the virtual camera pill shows *Ready* or *In use* when Teams, Zoom or another app is using it.
- When a source disconnects, the preview and the virtual camera show a black image instead of a frozen frame.
- Installer available in 10 languages.

### Phone (Android)

- **Redesigned app** - full-height preview with a floating Connect/Disconnect button.
- **Settings panel** - resolution, quality, language, quick help; close it by swiping down.
- **11 languages**, same as on the computer, with instant switching.
- **Haptic feedback** for connecting, disconnecting and other actions.
- The camera is released after disconnecting.
- Language, resolution and quality are remembered.

> Updating from 0.1: install the new versions over the old ones; settings are kept.
