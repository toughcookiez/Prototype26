using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// Scene-placed networked object. The server watches for the last tank standing, announces the winner,
/// lets the losing player(s) pick an upgrade card, then respawns everyone for the next round.
public class MatchManager : NetworkBehaviour
{
    public static MatchManager Instance { get; private set; }

    [SerializeField] float restartDelay = 2.5f;
    [SerializeField] int cardsPerOffer = 5;
    [SerializeField] float pickTimeout = 20f;   // auto-picks a random card if the player takes too long

    /// -1 = round in progress, -2 = draw, otherwise the winning client's id.
    public readonly NetworkVariable<int> Winner = new NetworkVariable<int>(-1);
    /// True while losers are choosing a card.
    public readonly NetworkVariable<bool> Picking = new NetworkVariable<bool>(false);

    /// Which arena layout is in play (index into Levels.All). The server picks a new one each round.
    public readonly NetworkVariable<int> LevelIndex = new NetworkVariable<int>(0);

    /// False while players wait in the lobby; the host starts the match with ServerStartGame().
    public readonly NetworkVariable<bool> GameStarted = new NetworkVariable<bool>(false);

    /// Card ids offered to the local player right now (null when nothing to pick).
    [System.NonSerialized] public int[] CurrentOffer;   // not serialized: Unity would turn a null array into an empty one in the scene

    bool roundOver;
    float roundStart;                    // server: when the current round began (Point Blank / Long Haul)
    int worstDeficit0, worstDeficit1;    // server: the most points each side has trailed by this match (Comeback)
    readonly Dictionary<ulong, int[]> offers = new Dictionary<ulong, int[]>();   // server only

    // Where a player starts: the current level's spawn points (the host is client 0), or the default corners
    public static Vector2 SpawnPoint(ulong clientId)
    {
        var level = Instance != null ? Levels.Get(Instance.LevelIndex.Value) : null;
        var host = level != null ? level.hostSpawn : new Vector2(-7f, -3.5f);
        var other = level != null ? level.clientSpawn : new Vector2(7f, 3.5f);
        return clientId == 0 ? host : other;
    }

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer) LevelIndex.Value = Random.Range(0, Levels.All.Length);
    }
    public override void OnNetworkDespawn() { if (Instance == this) Instance = null; }

    void Update()
    {
        // If the opponent leaves, everyone goes back to the lobby until the host starts again
        if (IsServer && GameStarted.Value && NetworkManager.ConnectedClientsIds.Count < 2) GameStarted.Value = false;
    }

    /// 3, 2, 1 while the lobby counts down to the start (0 = not counting).
    public readonly NetworkVariable<int> Countdown = new NetworkVariable<int>(0);
    bool starting;

    /// Server only: count down 3-2-1, then leave the lobby and begin the match with a fresh round.
    public void ServerStartGame()
    {
        if (!IsServer || GameStarted.Value || starting || NetworkManager.ConnectedClientsIds.Count < 2) return;
        StartCoroutine(StartCountdown());
    }

    IEnumerator StartCountdown()
    {
        starting = true;
        for (int n = 3; n >= 1; n--)
        {
            Countdown.Value = n;
            yield return new WaitForSecondsRealtime(1f);
            if (NetworkManager.ConnectedClientsIds.Count < 2)   // the opponent left: cancel
            {
                Countdown.Value = 0;
                starting = false;
                yield break;
            }
        }
        Countdown.Value = 0;
        starting = false;
        BeginMatch();
    }

    void BeginMatch()
    {
        // A brand new match: no points, no cards
        Score0.Value = 0; Score1.Value = 0;
        worstDeficit0 = worstDeficit1 = 0;
        Achievements.ServerResetMatch();
        GameOverWinner.Value = -1;
        GameStarted.Value = true;
        Winner.Value = -1;
        roundOver = false;
        roundStart = Time.time;
        foreach (var t in FindObjectsByType<TankHealth>(FindObjectsSortMode.None))
        {
            if (t.TryGetComponent(out TankMines mines)) mines.ServerClearMines();
            if (t.TryGetComponent(out TankUpgrades up)) up.ServerClearCards();
            t.ServerRespawn();
        }
    }

    // ---------------- Score ----------------

    public const int WinScore = 5;   // first to this many round wins takes the match

    /// Round wins for each side (slot 0 = the host, slot 1 = the other player).
    public readonly NetworkVariable<int> Score0 = new NetworkVariable<int>(0);
    public readonly NetworkVariable<int> Score1 = new NetworkVariable<int>(0);
    /// Slot of the player who won the match, or -1 while it is still being played.
    public readonly NetworkVariable<int> GameOverWinner = new NetworkVariable<int>(-1);

    /// True while the between-rounds scoreboard is on screen (it opens once the losing player has picked a card).
    public readonly NetworkVariable<bool> ScoreboardUp = new NetworkVariable<bool>(false);
    public const float ScoreboardTime = 3f;

    public static int SlotOf(ulong clientId) => clientId == NetworkManager.ServerClientId ? 0 : 1;
    public int ScoreOf(int slot) => slot == 0 ? Score0.Value : Score1.Value;

    /// Server only, from the game over screen: go back to the lobby for another match (the host starts it from there).
    public void ServerRematch()
    {
        if (!IsServer || GameOverWinner.Value < 0) return;
        GameStarted.Value = false;
    }

    // ---------------- Round flow (server) ----------------

    public void ServerOnTankDied()
    {
        if (!IsServer || roundOver) return;

        var tanks = FindObjectsByType<TankHealth>(FindObjectsSortMode.None);
        if (tanks.Length < 2) return;

        int alive = 0; TankHealth last = null;
        foreach (var t in tanks) if (t.IsAlive) { alive++; last = t; }
        if (alive > 1) return;

        roundOver = true;
        Winner.Value = alive == 1 ? (int)last.OwnerClientId : -2;

        // A point for the round winner; the first to WinScore wins the match (no cards, the game over screen takes over)
        if (alive == 1)
        {
            int slot = SlotOf(last.OwnerClientId);
            Achievements.ServerOnRoundWon(last.OwnerClientId, Time.time - roundStart, !last.DamagedThisRound);
            if (slot == 0) Score0.Value++; else Score1.Value++;
            worstDeficit0 = Mathf.Max(worstDeficit0, Score1.Value - Score0.Value);
            worstDeficit1 = Mathf.Max(worstDeficit1, Score0.Value - Score1.Value);
            if (ScoreOf(slot) >= WinScore) { GameOverWinner.Value = slot; SendMatchResults(slot); return; }
        }
        StartCoroutine(EndRound());
    }

    IEnumerator EndRound()
    {
        yield return new WaitForSeconds(restartDelay);

        // Everyone who didn't win picks a card (everyone, on a draw)
        bool cardsShown = false;
        if (CardLibrary.All.Count > 0)
        {
            offers.Clear();
            foreach (var t in FindObjectsByType<TankHealth>(FindObjectsSortMode.None))
            {
                if (Winner.Value >= 0 && t.OwnerClientId == (ulong)Winner.Value) continue;
                var ids = RandomOffer();
                offers[t.OwnerClientId] = ids;
                ShowCardsRpc(ids, RpcTarget.Single(t.OwnerClientId, RpcTargetUse.Temp));
            }

            if (offers.Count > 0)
            {
                cardsShown = true;
                Picking.Value = true;
                float waited = 0f;
                while (offers.Count > 0 && waited < pickTimeout) { waited += Time.deltaTime; yield return null; }

                // Time's up: pick randomly for anyone still choosing
                foreach (var kv in new List<KeyValuePair<ulong, int[]>>(offers))
                {
                    ServerPick(kv.Key, kv.Value[Random.Range(0, kv.Value.Length)]);
                    HideCardsRpc(RpcTarget.Single(kv.Key, RpcTargetUse.Temp));
                }
                Picking.Value = false;
            }
        }

        // Scoreboard for a few seconds (after the card screen has finished closing)
        if (cardsShown) yield return new WaitForSeconds(1.0f);
        ScoreboardUp.Value = true;
        yield return new WaitForSeconds(ScoreboardTime);
        ScoreboardUp.Value = false;

        // New round, new level (never the same one twice in a row), unless one was picked for testing
        if (forcedLevel >= 0) LevelIndex.Value = forcedLevel;
        else if (Levels.All.Length > 1)
            LevelIndex.Value = (LevelIndex.Value + Random.Range(1, Levels.All.Length)) % Levels.All.Length;

        foreach (var t in FindObjectsByType<TankHealth>(FindObjectsSortMode.None))
        {
            if (t.TryGetComponent(out TankMines mines)) mines.ServerClearMines();
            t.ServerRespawn();
        }
        Winner.Value = -1;
        roundOver = false;
        roundStart = Time.time;
    }

    int[] RandomOffer()
    {
        int total = CardLibrary.All.Count;
        var pool = new List<int>();
        for (int i = 0; i < total; i++) pool.Add(i);
        var result = new List<int>();
        for (int i = 0; i < cardsPerOffer && pool.Count > 0; i++)
        {
            int k = Random.Range(0, pool.Count);
            result.Add(pool[k]);
            pool.RemoveAt(k);
        }
        return result.ToArray();
    }

    /// Called (via TankUpgrades.PickCardRpc) when a player clicks a card.
    public void ServerPick(ulong clientId, int cardId)
    {
        if (!IsServer || !offers.TryGetValue(clientId, out var offered)) return;
        if (System.Array.IndexOf(offered, cardId) < 0) return;   // not one of the cards they were shown

        foreach (var up in FindObjectsByType<TankUpgrades>(FindObjectsSortMode.None))
            if (up.OwnerClientId == clientId) { up.ServerAddCard(cardId); break; }
        offers.Remove(clientId);
    }

    // ---------------- Level picking (testing) ----------------

    int forcedLevel = -1;                       // -1 = random each round
    public int ForcedLevel => forcedLevel;

    /// Server only: lock the arena to one level (index into Levels.All), or pass -1 for a random level each round.
    public void ServerSetLevel(int index)
    {
        if (!IsServer) return;
        forcedLevel = index < 0 ? -1 : Mathf.Clamp(index, 0, Levels.All.Length - 1);
        if (forcedLevel < 0) return;

        LevelIndex.Value = forcedLevel;
        if (roundOver) return;   // the next round will use it
        roundStart = Time.time;
        foreach (var t in FindObjectsByType<TankHealth>(FindObjectsSortMode.None))   // restart the round on the new layout
        {
            if (t.TryGetComponent(out TankMines mines)) mines.ServerClearMines();
            t.ServerRespawn();
        }
    }

    // ---------------- Level mechanics ----------------

    /// Server: a bullet hit a crate (Desert biome). Everyone applies the damage so the crate breaks for all at once.
    public void ServerHitCrate(int crateId)
    {
        if (IsServer) HitCrateRpc(crateId);
    }

    [Rpc(SendTo.Everyone)]
    void HitCrateRpc(int crateId) => ArenaTheme.HitCrate(crateId);

    // ---------------- Client messages ----------------

    [Rpc(SendTo.SpecifiedInParams)]
    void ShowCardsRpc(int[] cardIds, RpcParams rpcParams = default) => CurrentOffer = cardIds;

    /// Server: tell one player to unlock an achievement on their own Steam account.
    public void ServerUnlock(ulong clientId, Ach achievement)
    {
        if (IsServer) UnlockRpc((int)achievement, RpcTarget.Single(clientId, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void UnlockRpc(int achievement, RpcParams rpcParams = default) => Achievements.Unlock((Ach)achievement);

    /// Server: the match ended, so give each player their own result for the match achievements and win counter.
    void SendMatchResults(int winnerSlot)
    {
        foreach (ulong id in NetworkManager.ConnectedClientsIds)
        {
            int slot = SlotOf(id);
            MatchResultRpc(slot == winnerSlot, ScoreOf(slot), ScoreOf(1 - slot), slot == 0 ? worstDeficit0 : worstDeficit1,
                RpcTarget.Single(id, RpcTargetUse.Temp));
        }
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void MatchResultRpc(bool won, int ownScore, int opponentScore, int worstDeficit, RpcParams rpcParams = default)
        => Achievements.OnMatchFinished(won, ownScore, opponentScore, worstDeficit);

    [Rpc(SendTo.SpecifiedInParams)]
    void HideCardsRpc(RpcParams rpcParams = default) => CurrentOffer = null;
}
