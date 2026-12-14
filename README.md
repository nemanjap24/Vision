# Vision
[![Downloads](https://img.shields.io/github/downloads/adamosmanski/Vision/total)](https://github.com/adamosmanski/Vision/releases)
[![Release](https://img.shields.io/github/v/release/adamosmanski/Vision?include_prereleases)](https://github.com/adamosmanski/Vision/releases)
[![License](https://img.shields.io/github/license/adamosmanski/Vision)](LICENSE)
[![buycoffee.to](https://img.shields.io/badge/buycoffee.to-%E2%98%95-FFDD00)](https://buycoffee.to/laos144)


**English** | [Polski](README.pl.md)

Turn your Android phone - or any webcam - into a smarter camera for your Windows PC or Mac, with custom backgrounds and 13 teleport effects.

Vision streams video from your phone's camera over Wi-Fi to your computer, where it appears as a regular webcam ("DirectShow Softcam") in Teams, Zoom, Discord, OBS, or any browser.

## Features

- **Phone as a webcam** - use the front or rear camera, choose the resolution (480p, 720p, 1080p) and image quality.
- **Computer cameras too** - built-in laptop cameras and USB webcams work as a video source as well.
- **Automatic connection** - your phone discovers your computer on the local network, no IP address needed.
- **Virtual camera** - video is available to any application that supports DirectShow cameras. The app shows whether Teams, Zoom or another app is currently using it.
- **Custom backgrounds** - use an image or a looping video instead of your real background. Person segmentation runs on the GPU (DirectML) or on the CPU.
- **Teleportation** - disappear and reappear with one of 13 effects inspired by anime, comics and films (press **T**).
- **11 languages** - Polish, English, French, German, Spanish, Portuguese, Italian, Czech, Turkish, Japanese and Simplified Chinese, switchable without restarting.

### Teleport effects

| Effect | Inspired by |
|---|---|
| Instant Transmission | Dragon Ball Z |
| Karasu Bunshin | Naruto |
| Ranger Teleport (6 beam colors) | Power Rangers |
| Kawarimi no Jutsu | Naruto |
| Kamui | Naruto |
| BAMF! | X-Men |
| Hiraishin no Jutsu | Naruto |
| Sling Ring | Doctor Strange |
| Shunshin no Jutsu | Naruto |
| Apparition | Harry Potter |
| Mjölnir | Thor |
| Speed Force | The Flash |
| Jack Out | The Matrix |

## macOS

The macOS app has the same features as the Windows one. The differences:

- **Requirements:** Apple Silicon, macOS 14 or later.
- **Virtual camera:** Vision sends video to the camera that ships with [OBS Studio](https://obsproject.com) (version 30 or later). One-time setup: install OBS, open it, click **Start Virtual Camera**, allow the extension in *System Settings → General → Login Items & Extensions → Camera Extensions*, then quit OBS and reopen Vision. Choose **OBS Virtual Camera** in Teams, Zoom or Discord. OBS and Vision cannot feed the camera at the same time, and Vision cannot show whether an app is using it.
- **Camera access:** macOS asks the first time you select a camera. You can change it later in *System Settings → Privacy & Security → Camera*.
- **Phone:** video arrives on TCP port 5002, because AirPlay Receiver uses 5000. The phone finds the port by itself.
- **Background removal** runs on the GPU through CoreML, or on the CPU.
- **Your files** are in `~/Library/Application Support/Vision`.

To build the app you need the .NET SDK from `global.json` and the Xcode Command Line Tools:

```bash
installer/macos/build-app.sh
```

The result is `artifacts/mac/Vision.app`. It has a local (ad-hoc) signature. To give it to other people, sign it with a Developer ID (`CODESIGN_IDENTITY`) and notarize it.

## Requirements

For Windows:


| | Minimum |
|---|---|
| Computer | Windows 10 or 11, 64-bit |
| Phone | Android 6.0 or later, with a camera |
| Network | Phone and computer on the same local network (Wi-Fi or Ethernet + Wi-Fi) |
| Custom backgrounds | A graphics card supporting DirectX 12 is recommended |

## Installation

### Computer

1. Download `Vision-Setup-<version>.exe` from the [Releases](https://github.com/adamosmanski/Vision/releases) page.
2. Run the installer. Windows may display a SmartScreen warning because the installer is not signed with a code-signing certificate — select **More info → Run anyway**.
3. The installer registers the virtual camera and adds firewall rules for **private** networks (TCP port 5000 and UDP port 5001).

### Phone

1. Download `Vision-<version>.apk` from the [Releases](https://github.com/adamosmanski/Vision/releases) page directly to your phone.
2. Open the file and allow installation from this source when prompted by Android.

## Usage

1. Launch **Vision** on your computer.
2. Choose the video source in the top bar: **Phone (Wi-Fi)** or one of your computer's cameras.
3. For the phone: launch **Vision** on the phone and tap **Connect to computer**. Allow camera access when prompted.
4. In Teams, Zoom, Discord or another application, select **DirectShow Softcam** as your camera.

On the computer:

- The floating bar under the preview rotates (left/right), mirrors and resets the image sent to the virtual camera.
- **Background** opens the background library. **Add background…** copies an image or video to `%AppData%\Vision\Backgrounds`.
- **Teleport** lets you pick the effect (and the beam color for Ranger Teleport). **T** triggers it; a custom background must be on.
- **Settings** - default mirroring per source, start with Windows, start minimized, remember the last background and source, GPU/CPU for background removal, and the language.
- The dot in the status bar is green while the source is connected; the pill in the top right corner shows whether the virtual camera is ready or in use.

On the phone, resolution, quality and language are in **Settings** (gear icon). Swipe the panel down to close it.

The preview window displays exactly what other people see. When the source disconnects, the virtual camera shows a black image instead of a frozen frame.

## Troubleshooting

**Phone cannot find the computer**
- Both devices must be on the same network. Guest networks on routers often block communication between connected devices.
- In Windows, the network must be set to **Private** (*Settings → Network & Internet → Network properties*), because the firewall rules apply only to private networks.
- Make sure Vision is running on your computer and **Phone (Wi-Fi)** is selected as the source — the status bar should display "Waiting for phone".

**Computer camera shows "used by another app"**
- A camera can be used by only one application at a time. Turn it off in Teams/Zoom and choose **DirectShow Softcam** there instead.
- If there is no image at all, allow desktop apps to use the camera in *Settings → Privacy & security → Camera*.

**Application cannot detect the "DirectShow Softcam" camera**
- Close the application (for example, also exit Discord from the system tray) and launch it again — the camera list is loaded at startup.
- 32-bit applications cannot detect the 64-bit virtual camera.

**Video is stuttering**
- Use a 5 GHz Wi-Fi network or connect your computer to the router via Ethernet.
- Lower the resolution or image quality on your phone.
- Disable battery optimization restrictions for Vision in your phone's battery settings.

**Video freezes when the phone screen turns off**
- Android stops the camera when the application moves to the background. Vision prevents the screen from turning off automatically, but manually locking your phone will interrupt streaming.

## Building from source

Requirements: Visual Studio 2026 with the **.NET desktop development** and **.NET Multi-platform App UI development (MAUI)** workloads, along with the Android SDK. The .NET SDK version is specified in `global.json`.

```bash
git clone https://github.com/adamosmanski/Vision.git
cd Vision
dotnet build Vision.slnx
dotnet test
```

The virtual camera requires one-time Softcam registration (run as administrator):

```bash
regsvr32 third_party\softcam\softcam.dll
```

### Repository structure

```
src/
  Vision.Protocol/   shared protocol for phone and computer (frames, discovery, ports)
  Vision.Core/       code shared by the computer apps: video pipeline, effects, backgrounds, networking, view models
  Vision.Desktop/    Windows application (WPF): window, local cameras, Softcam virtual camera
  Vision.Mac/        macOS application (Avalonia): window, AVFoundation cameras, OBS virtual camera
  Vision.Mobile/     Android application (.NET MAUI, CameraX): camera capture and video streaming
tests/               unit tests
tools/               developer tools (e.g. Vision.TestSender: sends test video without a phone)
third_party/         third-party libraries bundled with the application
installer/           Windows installer script and macOS app build script
docs/                documentation
```

### How it works

```
Phone (CameraX) → JPEG → TCP :5000 → FrameReceiver → FramePipeline → Softcam → Teams / Zoom / Discord
                                                         │
                                                         ├ FrameComposer: rotation, mirroring, 1280×720 framing
                                                         └ BackgroundCompositor: person mask (RVM), background, teleportation
```

The phone discovers the computer by broadcasting a UDP request on port 5001. The computer responds with its port number and name.

## Support

Vision is free and open source. If it's useful to you, you can buy me a coffee:

<a href="https://buycoffee.to/laos144" target="_blank"><img src="https://buycoffee.to/static/img/share/share-button-primary--pl.png" width="234" alt="Buy me a coffee on buycoffee.to"></a>

## License

Vision is distributed under the [GNU GPL v3.0](LICENSE) license.

The project uses libraries and models created by other authors — see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for details.
