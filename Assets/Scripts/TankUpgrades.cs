using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// The cards a player has picked. The list is server-written and synced, and every client builds the same stats from it.
public class TankUpgrades : NetworkBehaviour
{
    readonly NetworkList<int> cards = new NetworkList<int>();
    public TankStats Stats { get; private set; } = new TankStats();

    // ---- Player name (written by the owner, readable by everyone) ----
    readonly NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// This machine's player name: the Steam name when Steam is running, else one saved in PlayerPrefs ("player_name").
    public static string LocalName()
    {
        string n = SteamBackend.PlayerName;
        if (string.IsNullOrWhiteSpace(n)) n = PlayerPrefs.GetString("player_name", "");
        return Clean(n);
    }

    const int MaxNameLength = 12;

    static string Clean(string n)
    {
        if (string.IsNullOrWhiteSpace(n)) return "";
        n = n.Replace("<", "").Replace(">", "").Trim().ToUpperInvariant();
        return n.Length > MaxNameLength ? n.Substring(0, MaxNameLength) + "..." : n;   // too long: first 12 letters and "..."
    }

    /// What to call the player in this slot (0 = host, 1 = other): their name, or "PLAYER 1/2" if they have none.
    public static string LabelOfSlot(int slot)
    {
        foreach (var t in FindObjectsByType<TankUpgrades>(FindObjectsSortMode.None))
        {
            if (!t.IsSpawned || MatchManager.SlotOf(t.OwnerClientId) != slot) continue;
            string n = Clean(t.playerName.Value.ToString());
            if (n.Length > 0) return n;
        }
        return "PLAYER " + (slot + 1);
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner) playerName.Value = new FixedString64Bytes(LocalName());
        cards.OnListChanged += OnCardsChanged;
        Recompute();
    }

    public override void OnNetworkDespawn() => cards.OnListChanged -= OnCardsChanged;

    void OnCardsChanged(NetworkListEvent<int> e)
    {
        Recompute();
        if (IsOwner && e.Type == NetworkListEvent<int>.EventType.Add) Achievements.OnCardPicked(CardLibrary.Get(e.Value));
    }

    void Recompute()
    {
        var s = new TankStats();
        foreach (int id in cards)
        {
            var card = CardLibrary.Get(id);
            if (card != null) card.Apply(s);
        }
        Stats = s;
    }

    public void ServerAddCard(int id)
    {
        if (!IsServer) return;
        cards.Add(id);
        Recompute();
    }

    /// A new match starts: everyone begins without cards again.
    public void ServerClearCards()
    {
        if (!IsServer) return;
        cards.Clear();
        Recompute();
    }

    /// The owning player calls this when they click a card; the server checks it was actually offered.
    [Rpc(SendTo.Server)]
    public void PickCardRpc(int cardId)
    {
        if (MatchManager.Instance != null) MatchManager.Instance.ServerPick(OwnerClientId, cardId);
    }
}
