# Steam multiplayer setup

Already done in the project:
- `Packages/com.community.netcode.transport.facepunch` - the Facepunch Steam transport for Netcode, with Facepunch.Steamworks 2.3.2
  bundled. It is a local copy: the git version's assembly definition references an assembly that Netcode 2.x no longer has, so
  that reference was removed.
- The scripting define `STEAM_FACEPUNCH` is set (Project Settings > Player > Scripting Define Symbols). Remove it to switch Steam off.
- The game code: `SteamBackend.cs`, plus small hooks in `NetworkUI.cs` and `MainMenuUI.cs`.

To test:
1. Have the Steam client running and logged in, then press Play. The console should say `[Steam] Ready as <your name>`.
2. `SteamBackend.AppId` is 3999910 (this game's App ID).
3. Two players need two different Steam accounts. HOST GAME makes a Steam lobby and shows its 6-letter code; the other player types
   it into JOIN GAME. Friends can also press "Join Game" on you in the Steam friends list.
4. For a standalone build, put a `steam_appid.txt` containing `3999910` next to the .exe.

If Steam isn't running, the game falls back to the local-network lobby codes (typing an IP always uses the local path).
