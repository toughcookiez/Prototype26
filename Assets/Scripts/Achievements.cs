using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public enum Ach
{
    FirstBlood, MatchPoint, Flawless, Comeback, DownToTheWire,
    Rookie, Sergeant, Veteran, Streak,
    Ricochet, TripleBank, SelfTermination, PointBlank, LongHaul, Untouchable, CloseCall, Sharpshooter,
    Landmine, FullyCharged, Collector, FullDeck,
}

public enum HitSource { Other, Bullet, Mine }

/// Who dealt a hit and how, so the server can award kill achievements. Pass it to TankHealth.ServerTakeDamage.
public struct HitInfo
{
    public ulong attacker;
    public HitSource source;
    public int bounces;       // wall bounces the bullet had made
    public bool fullCharge;   // a fully charged (Overcharge) shot
}

/// Steam achievements. Each player unlocks their own, so the server works out what happened and tells the right client
/// (MatchManager.ServerUnlock / MatchResultRpc); everything below "Server side" runs only on the server.
/// The Steam API names are "ACH_" + the upper-case names listed in ApiNames: create them in the Steamworks partner site.
/// Without Steam (or without the STEAM_FACEPUNCH define) unlocks are only logged and remembered in PlayerPrefs.
public static class Achievements
{
    // ---- Tuning ----
    const int StreakTarget = 3;             // matches won in a row (this session)
    const float PointBlankTime = 5f;        // win a round faster than this (seconds)
    const float LongHaulTime = 60f;         // win a round that lasts longer than this
    const int TripleBankBounces = 3;
    const int SharpshooterHits = 10;        // bullets in a row that hit the opponent
    const int CollectorCards = 10;          // different cards picked, ever
    const int RookieWins = 10, SergeantWins = 50, VeteranWins = 100;   // match wins, ever

    static readonly Dictionary<Ach, string> ApiNames = new Dictionary<Ach, string>
    {
        { Ach.FirstBlood, "ACH_FIRST_BLOOD" }, { Ach.MatchPoint, "ACH_MATCH_POINT" }, { Ach.Flawless, "ACH_FLAWLESS" },
        { Ach.Comeback, "ACH_COMEBACK" }, { Ach.DownToTheWire, "ACH_DOWN_TO_THE_WIRE" },
        { Ach.Rookie, "ACH_ROOKIE" }, { Ach.Sergeant, "ACH_SERGEANT" }, { Ach.Veteran, "ACH_VETERAN" }, { Ach.Streak, "ACH_STREAK" },
        { Ach.Ricochet, "ACH_RICOCHET" }, { Ach.TripleBank, "ACH_TRIPLE_BANK" }, { Ach.SelfTermination, "ACH_SELF_TERMINATION" },
        { Ach.PointBlank, "ACH_POINT_BLANK" }, { Ach.LongHaul, "ACH_LONG_HAUL" }, { Ach.Untouchable, "ACH_UNTOUCHABLE" },
        { Ach.CloseCall, "ACH_CLOSE_CALL" }, { Ach.Sharpshooter, "ACH_SHARPSHOOTER" }, { Ach.Landmine, "ACH_LANDMINE" },
        { Ach.FullyCharged, "ACH_FULLY_CHARGED" }, { Ach.Collector, "ACH_COLLECTOR" }, { Ach.FullDeck, "ACH_FULL_DECK" },
    };

    public static string ApiName(Ach a) => ApiNames[a];

    static readonly HashSet<Ach> unlockedThisSession = new HashSet<Ach>();
    static int streak;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()   // statics survive between play sessions in the editor
    {
        unlockedThisSession.Clear();
        shotStreak.Clear();
        streak = 0;
    }

    // ================================================================ Client side (this machine's player)

    /// Unlocks an achievement for the local Steam account (safe to call repeatedly).
    public static void Unlock(Ach a)
    {
        if (!unlockedThisSession.Add(a)) return;
        string id = ApiNames[a];
#if STEAM_FACEPUNCH
        if (SteamBackend.Ready)
        {
            try
            {
                var ach = new Steamworks.Data.Achievement(id);
                if (!ach.State) { ach.Trigger(); Debug.Log("[Achievement] Unlocked " + id); }
            }
            catch (System.Exception e) { Debug.LogWarning("[Achievement] " + id + " failed: " + e.Message); }
            return;
        }
#endif
        if (PlayerPrefs.GetInt("ach_" + id, 0) == 0)
        {
            PlayerPrefs.SetInt("ach_" + id, 1);
            Debug.Log("[Achievement] (offline) Unlocked " + id);
        }
    }

    /// Adds to a lifetime counter. Uses the Steam stat of that name when it exists, and always keeps a PlayerPrefs copy
    /// so the count still works if the stat isn't set up in Steamworks yet.
    static int AddStat(string name, int by)
    {
        int local = PlayerPrefs.GetInt("stat_" + name, 0) + by;
        PlayerPrefs.SetInt("stat_" + name, local);
#if STEAM_FACEPUNCH
        if (SteamBackend.Ready)
        {
            try
            {
                if (Steamworks.SteamUserStats.AddStat(name, by)) return Mathf.Max(local, Steamworks.SteamUserStats.GetStatInt(name));
            }
            catch (System.Exception e) { Debug.LogWarning("[Achievement] stat " + name + " failed: " + e.Message); }
        }
#endif
        return local;
    }

    /// The match is over (sent by the server to each player). Handles the match-level achievements and the win counter.
    public static void OnMatchFinished(bool won, int ownScore, int opponentScore, int worstDeficit)
    {
        if (!won) { streak = 0; return; }

        Unlock(Ach.MatchPoint);
        if (opponentScore == 0) Unlock(Ach.Flawless);
        if (opponentScore == MatchManager.WinScore - 1) Unlock(Ach.DownToTheWire);
        if (worstDeficit >= MatchManager.WinScore - 1) Unlock(Ach.Comeback);

        if (++streak >= StreakTarget) Unlock(Ach.Streak);

        int wins = AddStat("total_wins", 1);
        if (wins >= RookieWins) Unlock(Ach.Rookie);
        if (wins >= SergeantWins) Unlock(Ach.Sergeant);
        if (wins >= VeteranWins) Unlock(Ach.Veteran);
    }

    /// This player just received a card. Tracks which different cards they have ever had.
    public static void OnCardPicked(CardDefinition card)
    {
        if (card == null) return;
        var picked = new HashSet<string>(PlayerPrefs.GetString("ach_cards", "").Split(new[] { '|' }, System.StringSplitOptions.RemoveEmptyEntries));
        if (picked.Add(card.name))
        {
            PlayerPrefs.SetString("ach_cards", string.Join("|", picked));
            PlayerPrefs.Save();
        }

        int have = 0;
        foreach (var c in CardLibrary.All) if (picked.Contains(c.name)) have++;   // (cards that were removed from the game don't count)
        if (have >= CollectorCards) Unlock(Ach.Collector);
        if (CardLibrary.All.Count > 0 && have >= CardLibrary.All.Count) Unlock(Ach.FullDeck);
    }

    // ================================================================ Server side

    static readonly Dictionary<ulong, int> shotStreak = new Dictionary<ulong, int>();

    static bool MatchActive =>
        MatchManager.Instance != null && MatchManager.Instance.GameStarted.Value && MatchManager.Instance.GameOverWinner.Value < 0;

    static void Notify(ulong clientId, Ach a)
    {
        if (MatchManager.Instance != null) MatchManager.Instance.ServerUnlock(clientId, a);
    }

    /// A new match begins: forget the shot streaks.
    public static void ServerResetMatch() => shotStreak.Clear();

    /// A tank was killed. Awards the shooter's kill achievements (Ricochet, Triple Bank, Fully Charged, Landmine) or Self-termination.
    public static void ServerOnKill(HitInfo hit, ulong victim)
    {
        if (!MatchActive || hit.source == HitSource.Other) return;

        if (hit.source == HitSource.Bullet)
        {
            if (hit.attacker == victim) { Notify(victim, Ach.SelfTermination); return; }
            if (hit.bounces >= 1) Notify(hit.attacker, Ach.Ricochet);
            if (hit.bounces >= TripleBankBounces) Notify(hit.attacker, Ach.TripleBank);
            if (hit.fullCharge) Notify(hit.attacker, Ach.FullyCharged);
        }
        else if (hit.source == HitSource.Mine && hit.attacker != victim) Notify(hit.attacker, Ach.Landmine);
    }

    /// A player won a round. `untouched` = they took no damage during it.
    public static void ServerOnRoundWon(ulong winner, float duration, bool untouched)
    {
        if (!MatchActive) return;
        Notify(winner, Ach.FirstBlood);
        if (duration < PointBlankTime) Notify(winner, Ach.PointBlank);
        if (duration > LongHaulTime) Notify(winner, Ach.LongHaul);
        if (untouched) Notify(winner, Ach.Untouchable);
    }

    /// A bullet is finished: it either hit the opponent or it didn't (wall, timeout, or its own shooter).
    public static void ServerShotResult(ulong shooter, bool hitOpponent)
    {
        if (shooter == ulong.MaxValue || !MatchActive) return;
        if (!hitOpponent) { shotStreak[shooter] = 0; return; }

        shotStreak.TryGetValue(shooter, out int n);
        shotStreak[shooter] = ++n;
        if (n >= SharpshooterHits) Notify(shooter, Ach.Sharpshooter);
    }

    /// A bullet narrowly missed a tank that was dashing.
    public static void ServerCloseCall(ulong dasher)
    {
        if (MatchActive) Notify(dasher, Ach.CloseCall);
    }
}
