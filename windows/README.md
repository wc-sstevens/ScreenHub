# ScreenHub for Windows

<img src="./assets/screenhub-logo-512.png" alt="ScreenHub logo" width="128">

A Windows desktop remote for Roku devices on the local network, built with .NET 8
and WPF. It talks to devices over the same External Control Protocol (ECP) the
Apple apps use, ported from `Shared/Backend` to C#.

The Windows app is called ScreenHub and has its own logo (`assets/`). It does
not use the Roam name or icon, which are trademarks of the upstream author.

## Download

Each release on the
[Releases page](https://github.com/wc-sstevens/ScreenHub/releases) has a
`ScreenHub-<version>-win-x64.zip`. Unzip it and run `ScreenHub.exe`; it is
self-contained, so .NET does not need to be installed. Windows SmartScreen may
warn about an unrecognised app on first launch, because the build is not
code-signed. Choose "More info" and then "Run anyway".

## Features

- SSDP discovery (`ST: roku:ecp`) on every active IPv4 adapter, plus adding a
  device by IP or host name
- Remote buttons: power, home, back, D-pad, OK, replay, options, search,
  playback, volume, mute, and TV inputs on Roku TVs
- Keyboard control while the window is focused: arrows, Enter (OK), Esc or
  Backspace (back), H (home), P (power, or all on for a group), K (keyboard), Space (play/pause), `,` and `.`
  (rewind, fast forward), `-` and `+` (volume), M (mute), Ctrl+F (search list)
- Typing text on the TV via `Lit_` keypresses
- App grid with icons, launching through `launch/<id>`
- Power falls back to Wake-on-LAN, sent from every adapter, when a TV in deep
  standby does not answer
- Folders: put TVs in nested folders such as `Courthouse/Floor 2`, create empty
  folders ahead of time, rename or delete folders (their TVs move up a level),
  and filter the tree by TV or folder name. Right-click a TV or folder for these.
- Groups: control several TVs as one, for example a video wall. Groups have
  separate "all on" and "all off" buttons instead of a toggle, so the screens
  never end up out of step, and every other button, app launch or typed text
  goes to all members at once. The app grid shows only apps that every member
  has. Create one from "Add device, folder or group", or right-click a TV and
  choose "Add to group".
- Online status: a green dot beside each TV that answers, checked every 15
  seconds
- A dark look modelled on the Mac app: gradient window, sidebar cards,
  compact rounded keys, and an app icon grid
- Press K to type on the TV
- Devices, folders and groups are saved to `%APPDATA%\ScreenHub\devices.json`

A device that answers HTTP 403 has "Control by mobile apps" limited. On the TV,
open Settings > System > Advanced system settings > Control by mobile apps and
choose Permissive.

## Layout

| Path | What |
| --- | --- |
| `src/ScreenHub.Core` | ECP client, SSDP discovery, Wake-on-LAN, device store, folder tree (`net8.0`, no Windows dependency) |
| `src/ScreenHub.App` | WPF user interface (`net8.0-windows`) |
| `ROADMAP.md` | Requested features, with what is and is not possible |
| `tests/ScreenHub.Core.Tests` | xUnit tests for the core library, runnable on any OS |

## Build

Requires the .NET 8 SDK on Windows.

```powershell
cd windows
dotnet test tests/ScreenHub.Core.Tests
dotnet run --project src/ScreenHub.App
```

Single-file build that runs without .NET installed:

```powershell
dotnet publish src/ScreenHub.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

The `Windows app` GitHub Actions workflow runs the tests and uploads this build
as an artifact on every change under `windows/`. Creating a tag named
`windows-v<version>` (for example `windows-v0.1.0`) also publishes a GitHub
release with the zipped build attached.

Windows Firewall may ask to allow the app on first scan. Discovery needs
inbound UDP replies on private networks.

## License

Same as the rest of the repository: PolyForm Noncommercial 1.0.0, see
`LICENSE.txt` at the repository root.
