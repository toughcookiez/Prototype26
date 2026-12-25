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

## Achievements

Code: `Assets/Scripts/Achievements.cs`. The server works out what happened and tells the right player's client to unlock it on their own Steam account.
Create these in the Steamworks partner site (Stats & Achievements) with exactly these API names:

ACH_FIRST_BLOOD, ACH_MATCH_POINT, ACH_FLAWLESS, ACH_COMEBACK, ACH_DOWN_TO_THE_WIRE, ACH_ROOKIE (10 wins), ACH_SERGEANT (50 wins),
ACH_VETERAN (100 wins), ACH_STREAK, ACH_RICOCHET, ACH_TRIPLE_BANK, ACH_SELF_TERMINATION, ACH_POINT_BLANK, ACH_LONG_HAUL,
ACH_UNTOUCHABLE, ACH_CLOSE_CALL, ACH_SHARPSHOOTER, ACH_LANDMINE, ACH_FULLY_CHARGED, ACH_COLLECTOR, ACH_FULL_DECK

Optional integer stat `total_wins` (match wins). If it is missing, the win count is kept in PlayerPrefs instead.
Thresholds (streak length, times, hit counts) are constants at the top of `Achievements.cs`.
