# ScreenHub roadmap

Feature requests for the Windows app, with what the TVs actually allow.

## Done

- **Look and feel like the Mac app.** Dark gradient window, sidebar cards with
  online dots, compact rounded keys with a red power key, centred remote, and
  an app icon grid. ScreenHub keeps its own name and logo.
- **TV groups.** Several TVs act as one, for example a 4-screen video wall.
  Power uses explicit `PowerOn` and `PowerOff` (with Wake-on-LAN as a fallback
  for on), so screens that are out of step all end up in the same state.

## Roku account: add or remove channels, sleep timer

Roku's local control API (ECP) is what ScreenHub uses. Checked against
[Roku's ECP documentation](https://developer.roku.com/docs/developer-program/dev-tools/external-control-api.md):

| Wanted | Possible? |
| --- | --- |
| Add a channel | Partly. `POST /install/<channelId>` opens the channel's store page on the TV, but someone still confirms the install on the TV with the remote. |
| Remove a channel | No ECP endpoint. Roku only allows removing on the device itself ([developer forum](https://forum.developer.roku.com/t/remove-a-channel-via-ecp/9192)). |
| Sleep timer | No ECP endpoint ([open feature request with Roku](https://community.roku.com/discussions/Wishlist/add-sleep-timer-to-external-control-protocol/735564)). |
| Sign in to a Roku account | Roku has no public API for third-party apps to sign in or manage an account's channels. |

What can be built:

1. **Add channel**: search or paste a channel id, then ScreenHub opens its
   install page on one TV or a whole group. Someone confirms on the TV.
2. **Scheduled power off** as a sleep timer replacement: ScreenHub sends
   `PowerOff` to a TV or group at a chosen time, as long as the PC is on.
3. **Remove channel**: only as a recorded key sequence through the TV's own
   menus. This depends on the menu layout and can break with Roku OS updates,
   so it is not recommended.

## Other TV brands

Each brand needs its own protocol and pairing. Ordered by how well they fit:

| Brand | Local API | Pairing |
| --- | --- | --- |
| LG webOS | SSAP over WebSocket, ports 3000/3001 | Accept a prompt on the TV once |
| Samsung Tizen (2016+) | WebSocket remote, ports 8001/8002 | Accept a prompt on the TV once, then a token |
| Android TV / Google TV (Sony, TCL, Hisense, Chromecast) | Android TV Remote protocol v2 over TLS | Type a PIN shown on the TV |
| Vizio SmartCast | HTTPS REST on port 7345 or 9000 | Type a PIN shown on the TV |
| Apple TV | The Apple app already supports it (`LocalPackages/RoamAppleTV`) | PIN |

Recommendation: start with the brands actually installed at the sites. If
there is a mix, LG and Samsung first, since they cover most commercial and
hospitality TVs and pair with one prompt. This needs the core library to move
from a Roku-only `EcpClient` to a per-brand driver interface, and each brand
needs a real TV to test against.
