using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

/// Minimal IMGUI menu: Host / Join by IP, plus round status text.
public class NetworkUI : MonoBehaviour
{
    [SerializeField] string address = "127.0.0.1";
    [SerializeField] ushort port = 7777;

    /// The upper-left debug overlay (Disconnect, role, level picker). Off for now; set to Application.isEditor to get it back in the editor.
    static readonly bool ShowDebugOverlay = false;

    GUIStyle big, centered;

    void Awake()
    {
        Application.runInBackground = true;   // so two windows on one PC both keep running
        if (GetComponent<CardPickerUI>() == null) gameObject.AddComponent<CardPickerUI>();
        if (GetComponent<MainMenuUI>() == null) gameObject.AddComponent<MainMenuUI>();
    }

    void OnGUI()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        float scale = Mathf.Max(1f, Screen.height / 540f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float w = Screen.width / scale, h = Screen.height / scale;

        big ??= new GUIStyle(GUI.skin.label) { fontSize = 32, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        centered ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };

        if (!nm.IsClient && !nm.IsServer) return;   // MainMenuUI draws the menu until a game is hosted or joined
        if (MainMenuUI.LobbyOpen || MainMenuUI.GameOverOpen || MainMenuUI.ScoreboardOpen || MainMenuUI.OptionsOpen) return;   // ...and the lobby / game over screens have their own UI

        if (!ShowDebugOverlay) return;   // players leave via the options menu

        if (GUI.Button(new Rect(8, 8, 100, 24), "Disconnect")) { nm.Shutdown(); return; }
        string role = nm.IsHost ? "Host" : nm.IsServer ? "Server" : "Client";
        GUI.Label(new Rect(8, 36, 300, 24), $"{role} - you are Player {nm.LocalClientId + 1}");

        if (Application.isEditor && MatchManager.Instance != null)
            GUI.Label(new Rect(8, 60, 300, 24), $"{Levels.BiomeOf(Levels.Get(MatchManager.Instance.LevelIndex.Value)).name} - {Levels.Get(MatchManager.Instance.LevelIndex.Value).name}");

        // Testing (editor only): the host can pick which level is played
        if (Application.isEditor && nm.IsServer && MatchManager.Instance != null)
        {
            var lm = MatchManager.Instance;
            int n = Levels.All.Length, cur = lm.LevelIndex.Value;
            if (GUI.Button(new Rect(8, 86, 56, 22), "< Prev")) lm.ServerSetLevel((cur + n - 1) % n);
            if (GUI.Button(new Rect(68, 86, 56, 22), "Next >")) lm.ServerSetLevel((cur + 1) % n);
            if (GUI.Button(new Rect(128, 86, 90, 22), lm.ForcedLevel < 0 ? "Random (on)" : "Random")) lm.ServerSetLevel(-1);
        }

        // (The "Player X wins!" banner after a round is drawn by MainMenuUI.GameOver.cs)
    }

    /// Called by the main menu.
    public ushort Port => port;

    public void Host()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;
        if (SteamBackend.Ready) HostSteam(nm); else StartHost(nm);
    }

    async void HostSteam(NetworkManager nm, bool quickMatch = false)
    {
        LoadingOverlay.Begin("CREATING LOBBY");
        bool ok;
        try { ok = await SteamBackend.HostAsync(nm, quickMatch); }
        finally { LoadingOverlay.End(); }
        if (ok) nm.StartHost();
        else StartHost(nm);   // Steam lobby failed: fall back to a local-network game
    }

    /// Quick match: join an open quick-match lobby, or open one and wait for an opponent. Needs Steam; onFail is called without it.
    public async void FindMatch(System.Action onFail)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;
        if (!SteamBackend.Ready) { onFail?.Invoke(); return; }
        LoadingOverlay.Begin("SEARCHING FOR MATCH");
        bool joined;
        try { joined = await SteamBackend.FindMatchAsync(nm); }
        finally { LoadingOverlay.End(); }
        if (!joined) HostSteam(nm, true);   // nobody waiting: become the lobby others will find
    }

    /// Join over Steam with a lobby code. onFail is called if no lobby has that code.
    public async void JoinSteam(string code, System.Action onFail)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;
        LoadingOverlay.Begin("FINDING LOBBY");
        bool ok;
        try { ok = await SteamBackend.JoinCodeAsync(nm, code); }
        finally { LoadingOverlay.End(); }
        if (!ok) onFail?.Invoke();
    }

    public void Join(string ip)
    {
        if (NetworkManager.Singleton == null) return;
        if (!string.IsNullOrWhiteSpace(ip)) address = ip;
        StartClient(NetworkManager.Singleton);
    }

    void StartHost(NetworkManager nm)
    {
        var udp = nm.GetComponent<UnityTransport>();
        nm.NetworkConfig.NetworkTransport = udp;   // (a Steam game may have switched it)
        udp.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        nm.StartHost();
    }

    void StartClient(NetworkManager nm)
    {
        var udp = nm.GetComponent<UnityTransport>();
        nm.NetworkConfig.NetworkTransport = udp;
        udp.SetConnectionData(address.Trim(), port);
        nm.StartClient();
    }
}
