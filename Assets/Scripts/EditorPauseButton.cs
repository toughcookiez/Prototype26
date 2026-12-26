#if UNITY_EDITOR
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// Editor-only debug aid: the F8 key toggles pause for every connected editor at once. It freezes the game instantly by setting
/// Time.timeScale to 0, and sends the new state to the other players over a named network message (the server relays it
/// between clients). It does not exist in builds (the whole file is compiled out), so a build never reacts to it.
/// (timeScale rather than EditorApplication.isPaused, so the key keeps working while paused.)
public class EditorPauseButton : MonoBehaviour
{
    const string Msg = "EditorPause";

    bool paused;
    float savedScale = 1f;
    CustomMessagingManager registeredOn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<EditorPauseButton>() != null) return;
        var go = new GameObject("Editor Pause Button");
        DontDestroyOnLoad(go);
        go.AddComponent<EditorPauseButton>();
    }

    void Update()
    {
        // (re)register the message handler whenever a network session starts
        var nm = NetworkManager.Singleton;
        var cmm = nm != null && nm.IsListening ? nm.CustomMessagingManager : null;
        if (cmm != registeredOn)
        {
            registeredOn = cmm;
            cmm?.RegisterNamedMessageHandler(Msg, OnMessage);
        }

        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) SetPaused(!paused, ulong.MaxValue);
    }

    /// Applies the state here and tells everyone else (except `from`, the player it came from; MaxValue = it started here).
    void SetPaused(bool value, ulong from)
    {
        if (value != paused)
        {
            paused = value;
            if (paused) { savedScale = Time.timeScale > 0f ? Time.timeScale : 1f; Time.timeScale = 0f; }
            else Time.timeScale = savedScale;
        }

        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
        using var writer = new FastBufferWriter(1, Allocator.Temp);
        writer.WriteValueSafe(paused);
        if (nm.IsServer)
        {
            foreach (var id in nm.ConnectedClientsIds)
                if (id != nm.LocalClientId && id != from) nm.CustomMessagingManager.SendNamedMessage(Msg, id, writer);
        }
        else if (from == ulong.MaxValue) nm.CustomMessagingManager.SendNamedMessage(Msg, NetworkManager.ServerClientId, writer);
    }

    void OnMessage(ulong senderId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out bool value);
        SetPaused(value, senderId);   // (the server passes it on to the other clients)
    }

    void OnDestroy() { if (paused) Time.timeScale = savedScale; }
}
#endif
