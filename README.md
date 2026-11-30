<div align="center">

# 🎮 GameTracker

**A modern game library and playtime tracker for Windows.**

GameTracker finds the games installed on your PC, tracks how long you actually play them,
and gives you one clean place to browse, search, and launch everything.

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![WinUI 3](https://img.shields.io/badge/WinUI-3-8B5CF6)
![License](https://img.shields.io/badge/license-MIT-22C55E)
![Build](https://github.com/Neeraj-Namrani/GameTracker/actions/workflows/build.yml/badge.svg)

</div>

---

## Overview

Most launchers only know about their own store. GameTracker scans the common places games
are installed on Windows, merges everything into a single library, and keeps a running
total of your playtime — all stored locally on your machine.

Built with **C#**, **.NET 8**, and **WinUI 3** (Windows App SDK), with a custom title bar,
a responsive card grid, and full dark/light theming.

## Screenshots

| Library (dark) | Library (light) |
| :---: | :---: |
| ![Library in dark theme](docs/screenshots/library-dark.png) | ![Library in light theme](docs/screenshots/library-light.png) |

| Settings (dark) | Settings (light) |
| :---: | :---: |
| ![Settings in dark theme](docs/screenshots/settings-dark.png) | ![Settings in light theme](docs/screenshots/settings-light.png) |

![Game details view](docs/screenshots/details-light.png)

## Features

- **Automatic detection** of installed games from:
  - Steam — every library folder listed in `libraryfolders.vdf`
  - Epic Games — launcher manifests
  - Xbox app / Microsoft Store
  - Riot Games — VALORANT and League of Legends
  - Roblox
- **Playtime tracking** — playtime is counted while a game is running and saved automatically.
- **Launch games** straight from the details view, including `steam://` links.
- **Search and sort** by name, playtime, recently played, or currently running.
- **Details view** with artwork, platform, install location, playtime, and last played.
- **Themes** — System, Dark, or Light, remembered between sessions.
- **Data tools** — export your library to JSON, save manually, or reset playtime.
- **Artwork** pulled from each game's executable and cached locally.

## Getting started

### Requirements

- Windows 10 version 1809 (build 17763) or newer, or Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) (17.8 or newer) with the
  **.NET desktop development** and **Windows application development** workloads

### Download the project

**Option A — Download as ZIP (easiest, no Git required)**

1. Click the green **Code** button at the top of this repository.
2. Choose **Download ZIP**.
3. Extract the ZIP to a folder, then open `GameTracker.slnx` in Visual Studio.

**Option B — Clone with Git**

```bash
git clone https://github.com/Neeraj-Namrani/GameTracker.git
cd GameTracker
```

### Build and run

1. Open `GameTracker.slnx` in Visual Studio.
2. Set the platform to **x64**.
3. Press **F5**.

Visual Studio registers the app as an MSIX package when it starts, which is what WinUI 3
packaged apps need.

Prefer the command line?

```bash
dotnet build GameTracker\GameTracker.csproj -p:Platform=x64
```

> **Running the loose executable:** the `.exe` in `bin\` is a packaged app and needs the
> Windows App SDK runtime. Installing the
> [Windows App SDK runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads)
> lets it run outside Visual Studio.

### Packaging

To produce an installable `.msix`, use **Project → Publish → Create App Packages** in
Visual Studio. The signing certificate is not part of this repository, so the first time
you package, Visual Studio asks you to create or select one — that is expected. Publishing
to the Store requires a certificate issued for your own publisher identity.

## How it works

| Piece | Responsibility |
| --- | --- |
| `GameScanner` | Runs every store scanner independently and merges the results |
| `SteamScanner` | Reads the registry, `libraryfolders.vdf`, and `appmanifest_*.acf` files |
| `EpicScanner` | Parses the Epic launcher's `.item` manifests |
| `MicrosoftStoreScanner` | Scans the Xbox app's `C:\XboxGames` installs |
| `RiotScanner` / `RobloxScanner` | Detect well-known Riot and Roblox executables |
| `ExecutableFinder` | Picks the most likely main `.exe` from an install folder |
| `GameArtworkManager` | Extracts and caches game icons through the Windows Shell |
| `GameProcessTracker` | Takes one fast process snapshot per tick and matches games against it |
| `GameDataManager` | Loads and saves playtime, settings, and JSON exports |

Playtime is sampled every 3 seconds. A game counts as running when a process matches its
executable, or when a process is running from inside its install folder (handy for
launchers and games that restart themselves).

## Project structure

```text
GameTracker/
├── GameTracker.slnx               # Solution
├── docs/screenshots/              # README images
├── GameTracker/
│   ├── App.xaml                   # Application resources and themes
│   ├── MainWindow.xaml            # Library, details, and settings views
│   ├── MainWindow.xaml.cs         # Window, scanning, tracking, dialogs
│   ├── Game.cs                    # Game model
│   ├── GameScanner.cs             # Store scanner orchestration
│   ├── SteamScanner.cs
│   ├── EpicScanner.cs
│   ├── MicrosoftStoreScanner.cs
│   ├── RiotScanner.cs
│   ├── RobloxScanner.cs
│   ├── ExecutableFinder.cs
│   ├── GameArtworkManager.cs
│   ├── GameProcessTracker.cs
│   ├── GameDataManager.cs
│   ├── GameRunningVisibilityConverter.cs
│   ├── StringToVisibilityConverter.cs
│   ├── Assets/                    # Package logos and splash screen
│   └── Package.appxmanifest
└── .gitignore
```

## Where your data lives

Everything stays on your PC — GameTracker makes no network requests.

```text
%LOCALAPPDATA%\GameTracker\
├── gamedata.json    # Playtime and last-played per game
├── settings.json    # Theme choice
└── Artwork\         # Cached game icons
```

For the packaged build, Windows redirects this folder into the app's package storage.

## Troubleshooting

**The app closes immediately when I run the `.exe`.**
Start it with **F5** from Visual Studio, or install the
[Windows App SDK runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads).
Packaged WinUI apps need it when launched outside of Visual Studio.

**No games were found.**
GameTracker only sees games installed through the supported stores. Use
**Settings → Rescan games** after installing something new.

**Playtime is missing for a game.**
Playtime starts counting the first time GameTracker sees the game running, so it begins
from zero on first launch.

## Notes and limitations

- Steam playtime is not imported; GameTracker measures time from when it first sees a
  game running.
- Artwork comes from the game's executable icon, so games without a large icon may look
  less sharp.
- Only installed games are listed — nothing is fetched from store catalogs.

## License

Released under the [MIT License](LICENSE).
