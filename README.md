> **Legacy demo mod.** This targets the old demo build and is superseded by
> [train-goes-right-multiplayer](https://github.com/DauphinDM/train-goes-right-multiplayer)
> for the retail game.

# Train Goes Right Multiplayer Mod

Re-enables the game's unfinished Steam co-op stack. The demo still ships
`SteamLobby`, `FacepunchTransport`, `NetworkManager`, `CoopController` and the
network prefab registry, but never creates the network manager or lobby object.

This mod creates them at runtime, starts a Steam lobby, and exposes host/client
commands through
[Train Goes Right ModKit](https://github.com/DauphinDM/train-goes-right-modkit).

## Requirements

- Train Goes Right Demo `0.3.3.5` (same build on both machines)
- MelonLoader 0.7.3
- ModKit 0.3.0 or newer
- Steam running and logged in
- Both players install this mod and ModKit

## Install

```bash
git clone https://github.com/DauphinDM/train-goes-right-modkit.git
cd train-goes-right-modkit
./scripts/build.sh
./scripts/install.sh

cd ../train-goes-right-multiplayer
dotnet build -c Release
cp bin/Release/net6.0/TrainGoesRight.MultiplayerMod.dll "<Game>/Mods/"
```

## Native UI

The mod adds a native **MULTIPLAYER** button to the main menu and a lobby panel
built by cloning the game's own Settings parchment panel and button prefabs.

Because the main-menu button row is a fixed layout, the Multiplayer button
replaces the Wishlist button in that row; all other buttons are untouched.

Lobby panel:

- `Save: ...` — cycles through `.sav` files in the game's persistent data.
- `Max players: 2..8`.
- `Lobby: Public/Private`.
- `Cheats: ON/OFF` (server flag).
- `Time lock: ON/OFF` (freezes the game clock through `TimeCommands`).
- `CREATE LOBBY` — loads the selected save, then starts the Steam lobby once the
  player is active.
- `BROWSE LOBBIES` — public lobbies via Steam `LobbyList`, or private/public
  friend lobbies via each `Friend.Lobby`; rows show name, members and ID, click
  to join.
- `BACK`.

Host bar (appears after the lobby starts):

- lobby code,
- `Lobby: Public/Private` toggle, live via Steam `Lobby.SetPublic/SetPrivate`,
- `INVITE FRIENDS` — Steam invite overlay,
- `LEAVE LOBBY`,
- `HIDE`.

## CLI

`mpctl.py` talks to ModKit's remote command port (`27016`):

```bash
./mpctl.py status
./mpctl.py host 4
./mpctl.py lobby
./mpctl.py invite
./mpctl.py join 109775242715478563
./mpctl.py leave
```

## Host

Wait until the player character is visible before hosting. Hosting during the
loader transition can crash the unfinished game code.

```text
mp.host 4
mp.status
mp.invite
```

`mp.host` creates a Steam lobby and starts `NetworkManager.StartHost`. The
lobby ID is printed by the game log and is available with `mp.lobby`. Use
`mp.invite` to open the Steam invite overlay.

## Join

Accept a Steam invite, or use the lobby ID:

```text
mp.join 109775242715009703
mp.status
```

## Leave

```text
mp.leave
```

## Current limitations

- This is a best-effort re-enable of unfinished code. Hosting is verified: the
  lobby is created, `NetworkManager` reports `IsHost=true`, and Steam lobby
  creation succeeds.
- Joining requires a second Steam account/game instance; test that before
  relying on it for a real session.
- The original demo may not network every gameplay system. Network prefab
  registration, scene ownership and late-join behavior were never finished.
- Same game and mod versions are required.
- Do not use with players who have not agreed to modded multiplayer.

## License

MIT.
