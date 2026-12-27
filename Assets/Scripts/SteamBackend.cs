using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
#if STEAM_FACEPUNCH
using Steamworks;
using Steamworks.Data;
using Netcode.Transports.Facepunch;
#endif

/// Online play through Steam: a Steam lobby carries the 6-letter code, and the game itself runs over Steam's relay network
/// (no port forwarding). It does nothing until you add the scripting define STEAM_FACEPUNCH (see STEAM_SETUP.md), so the
/// project compiles without the Steam packages. When Steam isn't running (or not set up) Ready stays false and the game
/// falls back to the local-network lobby codes.
///
///   Host:  create a Steam lobby tagged with a random code -> start the host on the Steam transport.
///   Join:  find the lobby with that code (or accept a Steam invite / "Join Game") -> start the client on the Steam transport,
///          aimed at the lobby owner.
public class SteamBackend : MonoBehaviour
{
    /// This game's Steam App ID (480 would be Valve's "Spacewar" test app).
    public const uint AppId = 3999910;

    const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // same letters as LobbyCode

    /// True when Steam started and the Steam transport is available.
    public static bool Ready { get; private set; }

    /// The Steam account name, or null when Steam isn't running.
    public static string PlayerName
    {
        get
        {
#if STEAM_FACEPUNCH
            return Ready ? SteamClient.Name : null;
#else
            return null;
#endif
        }
    }

    /// The code of the lobby this machine is hosting (null if none).
    public static string LobbyCode { get; private set; }

    /// Does this look like a lobby code (6 letters/numbers) rather than an IP address?
    public static bool LooksLikeCode(string text)
    {
        if (text == null) return false;
        text = text.Replace(" ", "").Replace("-", "").ToUpperInvariant();
        if (text.Length != 6) return false;
        foreach (char c in text) if (Alphabet.IndexOf(c) < 0) return false;
        return true;
    }

    static string Clean(string code) => code.Replace(" ", "").Replace("-", "").ToUpperInvariant();

#if STEAM_FACEPUNCH
    static SteamBackend instance;
    static Lobby? lobby;
    static bool joining;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null || FindFirstObjectByType<SteamBackend>() != null) return;
        new GameObject("Steam").AddComponent<SteamBackend>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        Ready = false; LobbyCode = null; lobby = null; joining = false;   // (statics survive between play sessions)

        try
        {
            if (!SteamClient.IsValid) SteamClient.Init(AppId, false);
            Ready = SteamClient.IsValid;
        }
        catch (System.Exception e)
        {
            Debug.Log("[Steam] Not available, using local-network lobbies: " + e.Message);
            return;
        }

        SteamFriends.OnGameLobbyJoinRequested += OnLobbyJoinRequested;          // accepted an invite
        SteamFriends.OnGameRichPresenceJoinRequested += OnPresenceJoinRequested; // "Join Game" in the friends list
        Debug.Log("[Steam] Ready as " + SteamClient.Name);
    }

    void Update()
    {
        if (!Ready || !SteamClient.IsValid) return;
        SteamClient.RunCallbacks();

        // Leave the Steam lobby when the match ends or the connection drops
        var nm = NetworkManager.Singleton;
        if (lobby != null && !joining && (nm == null || (!nm.IsClient && !nm.IsServer))) Leave();
    }

    void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        if (Ready)
        {
            SteamFriends.OnGameLobbyJoinRequested -= OnLobbyJoinRequested;
            SteamFriends.OnGameRichPresenceJoinRequested -= OnPresenceJoinRequested;
            Leave();
            SteamClient.Shutdown();
        }
        Ready = false;
    }

    // ---------------------------------------------------------------- Host

    /// Creates the Steam lobby and points the network manager at the Steam transport. Call nm.StartHost() when true.
    public static async Task<bool> HostAsync(NetworkManager nm, bool quickMatch = false)
    {
        if (!Ready || nm == null) return false;
        var created = await SteamMatchmaking.CreateLobbyAsync(2);
        if (created == null) { Debug.LogWarning("[Steam] Could not create a lobby"); return false; }

        var l = created.Value;
        string code = RandomCode();
        l.SetData("code", code);
        l.SetData("game", Application.productName);
        if (quickMatch) l.SetData("quick", "1");   // only these lobbies are offered to "Find Match" (code lobbies stay private to their code)
        l.SetPublic();          // so the code search can find it
        l.SetJoinable(true);
        lobby = l;
        LobbyCode = code;

        SteamFriends.SetRichPresence("connect", l.Id.Value.ToString());   // lets friends press "Join Game"
        UseSteamTransport(nm, SteamClient.SteamId.Value);
        return true;
    }

    static string RandomCode()
    {
        var chars = new char[6];
        for (int i = 0; i < chars.Length; i++) chars[i] = Alphabet[Random.Range(0, Alphabet.Length)];
        return new string(chars);
    }

    // ---------------------------------------------------------------- Join

    /// Finds the lobby with this code and joins it. False if there is none (or it's full).
    public static async Task<bool> JoinCodeAsync(NetworkManager nm, string code)
    {
        if (!Ready || nm == null) return false;
        joining = true;
        try
        {
            var found = await SteamMatchmaking.LobbyList
                .WithKeyValue("code", Clean(code))
                .WithSlotsAvailable(1)
                .FilterDistanceWorldwide()
                .RequestAsync();
            if (found == null || found.Length == 0) return false;
            return await JoinLobbyAsync(nm, found[0]);
        }
        finally { joining = false; }
    }

    /// Quick match: joins any open lobby that is waiting for a "Find Match" opponent. False if there is none.
    public static async Task<bool> FindMatchAsync(NetworkManager nm)
    {
        if (!Ready || nm == null) return false;
        joining = true;
        try
        {
            var found = await SteamMatchmaking.LobbyList
                .WithKeyValue("game", Application.productName)
                .WithKeyValue("quick", "1")
                .WithSlotsAvailable(1)
                .FilterDistanceWorldwide()
                .RequestAsync();
            if (found == null) return false;
            foreach (var l in found)
                if (await JoinLobbyAsync(nm, l)) return true;   // (a lobby can fill up or close while we ask)
            return false;
        }
        finally { joining = false; }
    }

    static async Task<bool> JoinLobbyAsync(NetworkManager nm, Lobby l)
    {
        var result = await l.Join();
        if (result != RoomEnter.Success) return false;
        lobby = l;
        SteamFriends.SetRichPresence("connect", l.Id.Value.ToString());
        UseSteamTransport(nm, l.Owner.Id.Value);
        return nm.StartClient();
    }

    async void OnLobbyJoinRequested(Lobby l, SteamId friend) => await JoinFromInvite(l);

    async void OnPresenceJoinRequested(Friend friend, string connect)
    {
        if (!ulong.TryParse(connect, out ulong id)) return;
        var l = await SteamMatchmaking.JoinLobbyAsync(id);
        if (l != null) await JoinFromInvite(l.Value);
    }

    async Task JoinFromInvite(Lobby l)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || nm.IsClient || nm.IsServer || joining) return;   // already in a game
        joining = true;
        try { await JoinLobbyAsync(nm, l); }
        finally { joining = false; }
    }

    // ---------------------------------------------------------------- Shared

    static void UseSteamTransport(NetworkManager nm, ulong targetSteamId)
    {
        var transport = nm.GetComponent<FacepunchTransport>();
        if (transport == null) transport = nm.gameObject.AddComponent<FacepunchTransport>();
        transport.targetSteamId = targetSteamId;
        nm.NetworkConfig.NetworkTransport = transport;
    }

    public static void Leave()
    {
        if (lobby != null) { try { lobby.Value.Leave(); } catch (System.Exception) { } }
        lobby = null;
        LobbyCode = null;
        if (Ready && SteamClient.IsValid) { try { SteamFriends.ClearRichPresence(); } catch (System.Exception) { } }
    }

    /// Opens Steam's "invite a friend" window for the current lobby.
    public static void OpenInvite()
    {
        if (Ready && lobby != null) SteamFriends.OpenGameInviteOverlay(lobby.Value.Id);
    }
#else
    // Steam support is switched off: nothing to host or join through Steam.
    public static Task<bool> HostAsync(NetworkManager nm, bool quickMatch = false) => Task.FromResult(false);
    public static Task<bool> FindMatchAsync(NetworkManager nm) => Task.FromResult(false);
    public static Task<bool> JoinCodeAsync(NetworkManager nm, string code) => Task.FromResult(false);
    public static void Leave() { }
    public static void OpenInvite() { }
#endif
}
