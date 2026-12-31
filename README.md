<div align="center">

<img src="docs/images/logo.png" alt="" width="104">

# G-Notch

**A living island at the top of Windows 11.**<br>
Music, timers, messages and quick tools in one small notch, with a dock and a desktop that move with your day.

<img src="https://img.shields.io/badge/version-6.12-FFD60A?style=flat-square" alt="Version 6.12">
<img src="https://img.shields.io/badge/Windows-11-0A84FF?style=flat-square" alt="Windows 11">
<img src="https://img.shields.io/badge/channel-beta-FF9F0A?style=flat-square" alt="Beta">
<a href="LICENSE"><img src="https://img.shields.io/badge/licence-GPL--3.0-34C759?style=flat-square" alt="Licence: GPL-3.0"></a>

**[Download](https://github.com/xJoyal/G-Notch/releases/latest)** · [Try it in your browser](https://xjoyal.github.io/G-Notch/demo/) · [Documentation](docs/README.md) · [Changelog](CHANGELOG.md)

<a href="https://xjoyal.github.io/G-Notch/demo/"><img src="docs/images/preview.webp" alt="G-Notch in motion: the notch opens and changes page, photos arrive from a phone, and the settings" width="820"></a>

</div>

## What it does

| | |
|---|---|
| **Notch** | Song, timer, battery, weather, downloads, meetings and messages. Eleven styles. |
| **Dock** | Replaces the taskbar if you like: live previews, groups, folders, volume for each app. |
| **Music** | Nine desktop scenes that move with the sound, and lyrics word by word. |
| **Wallpaper** | Eighteen living scenes, moving wallpapers, and seasons with snow you can play with. |
| **Study** | Focus timer, timetable, exam plans, quiz cards, tasks, notes and habits. |
| **Tools** | One search bar for sums, units, translation, screenshots, recording, text from the screen and much more. |
| **Phone** | Photos, files and links over your Wi-Fi, and your phone as a remote. No app needed. |

Type `discover` in the search bar to see everything, with a button to try each.

## Living wallpapers

Drawn live by the graphics chip. They follow your hour and weather, and answer your cursor and your clicks.

<p align="center"><img src="docs/images/scenes.webp" alt="Living wallpapers: a meadow under summer clouds, a train across a still sea, a city in neon rain, a whale before the moon, a forest stream, northern lights, a lantern festival and Mount Fuji" width="820"></p>

## Meet Germu

A pup made of light. She lives in the notch, follows your cursor and sleeps at night. In the living wallpapers you meet her as a real little dog.

<p align="center"><img src="docs/images/germu.png" alt="Germu in eight moods: idle, peek, happy, love, alert, sleepy, charging and stargazing" width="820"></p>

## Get started

You need Windows 11, 64-bit. Nothing else.

1. Download the zip from the [latest release](https://github.com/xJoyal/G-Notch/releases/latest) and unpack it to a folder of your own, not Program Files.
2. Run `GermuNotch.exe`. It asks what it may change; everything is off until you say yes, and [each can be undone](docs/getting-started.md#what-it-changes-in-windows).

| Do this | To |
|---|---|
| Rest the cursor on the notch | Open it |
| **Ctrl+Alt+F** | Search, or say what to do: `tea 5 min`, `20% of 850` |
| **Alt+Space** | Open Control Center |
| Right-click the G-Notch icon beside the clock | Open the settings |

Phone, Chrome helper, frame rate and calendar need one step each: see [Setup](docs/setup.md).

## Private by design

No account, no ads, no tracking. Your data stays in plain files in G-Notch's own folder. [What goes online, and when](docs/privacy.md), is one table.

## Questions

<details><summary><b>Why is there no installer?</b></summary>

G-Notch runs from its own folder and keeps its settings there. It needs no administrator rights; only phone sharing, the frame rate in games and the network use of apps ask for them, once each.

</details>

<details><summary><b>Windows says it protected my PC. Is the file safe?</b></summary>

The program is not signed with a paid certificate, so SmartScreen does not know who made it. To check your download, compare the zip with the **sha256** on the release page ([how](docs/setup.md#check-the-file)). Then click **More info** and **Run anyway**. Or [build it yourself](docs/building.md) with one script.

</details>

<details><summary><b>How much memory and processor does it use?</b></summary>

On our 16-thread laptop v4.15 takes about 150 MB, and under half a percent of the processor while snow falls on the desktop. A moving wallpaper costs more, mostly on the graphics chip. [All numbers](docs/how-it-works.md#staying-light).

</details>

<details><summary><b>How do I remove it?</b></summary>

**Settings > General > Terminate**. It gives Windows back its taskbar, wallpaper and colours, then deletes the app and your G-Notch data. Files from your phone, recordings and voice notes stay. The Chrome helper you remove in Chrome. [More](docs/getting-started.md#remove).

</details>

## Documentation

| Page | About |
|---|---|
| [Getting started](docs/getting-started.md) | From download to a running notch in a minute. |
| [Setup](docs/setup.md) | Chrome helper, phone, frame rate and calendar, step by step. |
| [The notch](docs/notch.md) | One island at the top of the screen, in eleven styles. |
| [The dock](docs/dock.md) | An app bar of liquid glass, at the bottom, left or right. |
| [Wallpaper and clock](docs/desktop.md) | What is behind your icons: a photo, a video or text art, with a clock on top. |
| [Music and lyrics](docs/music-and-lyrics.md) | Scenes on the desktop that move with the real sound, and words as they are sung. |
| [Phone sharing](docs/phone-sharing.md) | Throw photos and files from an iPhone or Android to your PC, or use the phone as a remote. |
| [Control Center and panels](docs/control-center.md) | Quick switches, tasks, timers, clipboard, shelf and tools. |
| [Focus, water and reminders](docs/focus-and-reminders.md) | Your own reminders and daily tasks, a focus timer and a water goal. |
| [Settings](docs/settings.md) | One window that follows Windows' light or dark mode and your colour. |
| [Privacy](docs/privacy.md) | What leaves your PC, what stays, and who can reach it. |
| [How it works](docs/how-it-works.md) | The parts of the program and how they stay light. |
| [Building from source](docs/building.md) | One script, no SDK. |
| [Troubleshooting](docs/troubleshooting.md) | Common problems and what to do. |

## Building from source

```powershell
.\build.ps1
```

It uses the C# compiler that ships with Windows. More in [Building from source](docs/building.md).

## Contributing

Bug reports, ideas and code are welcome. Start with [Contributing](CONTRIBUTING.md) and the [code of conduct](CODE_OF_CONDUCT.md). Report security problems [privately](SECURITY.md).

## Acknowledgments

- [Microsoft Edge WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2), © Microsoft Corporation. Its two DLLs are included under [its own licence](THIRD-PARTY-NOTICES.md).
- [LRCLIB](https://lrclib.net) for lyrics, [Open-Meteo](https://open-meteo.com) for weather, [Wikimedia Commons](https://commons.wikimedia.org) for videos.

## Licence

G-Notch is free for everybody. You may use, study, share and change it under the [GNU General Public License v3.0](LICENSE); if you share a changed version, share its source under the same licence. It comes without a warranty.

Copyright © 2026 xJoyal and contributors
