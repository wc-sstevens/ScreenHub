# Windows app

A Windows desktop remote for Roku devices on the local network, built with .NET 8
and WPF. It talks to devices over the same External Control Protocol (ECP) the
Apple apps use, ported from `Shared/Backend` to C#.

The app name is a placeholder until a final name is chosen. It does not use the
Roam name or icon, which are trademarks of the upstream author.

## Features

- SSDP discovery (`ST: roku:ecp`) on every active IPv4 adapter, plus adding a
  device by IP or host name
- Remote buttons: power, home, back, D-pad, OK, replay, options, search,
  playback, volume, mute, and TV inputs on Roku TVs
- Keyboard control while the window is focused: arrows, Enter (OK), Esc or
  Backspace (back), H (home), P (power), Space (play/pause), `,` and `.`
  (rewind, fast forward), `-` and `+` (volume), M (mute), Ctrl+F (search list)
- Typing text on the TV via `Lit_` keypresses
- App grid with icons, launching through `launch/<id>`
- Power falls back to Wake-on-LAN, sent from every adapter, when a TV in deep
  standby does not answer
- Folders: put TVs in nested folders such as `Courthouse/Floor 2`, create empty
  folders ahead of time, rename or delete folders (their TVs move up a level),
  and filter the tree by TV or folder name. Right-click a TV or folder for these.
- Devices and folders are saved to `%APPDATA%\EcpRemote\devices.json`

A device that answers HTTP 403 has "Control by mobile apps" limited. On the TV,
open Settings > System > Advanced system settings > Control by mobile apps and
choose Permissive.

## Layout

| Path | What |
| --- | --- |
| `src/EcpRemote.Core` | ECP client, SSDP discovery, Wake-on-LAN, device store, folder tree (`net8.0`, no Windows dependency) |
| `src/EcpRemote.App` | WPF user interface (`net8.0-windows`) |
| `tests/EcpRemote.Core.Tests` | xUnit tests for the core library, runnable on any OS |

## Build

Requires the .NET 8 SDK on Windows.

```powershell
cd windows
dotnet test tests/EcpRemote.Core.Tests
dotnet run --project src/EcpRemote.App
```

Single-file build that runs without .NET installed:

```powershell
dotnet publish src/EcpRemote.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

The `Windows app` GitHub Actions workflow runs the tests and uploads this build
as an artifact on every change under `windows/`.

Windows Firewall may ask to allow the app on first scan. Discovery needs
inbound UDP replies on private networks.

## License

Same as the rest of the repository: PolyForm Noncommercial 1.0.0, see
`LICENSE.txt` at the repository root.
