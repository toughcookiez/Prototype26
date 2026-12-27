using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// The options menu: music and sound-effect volume, resume, and leave the game. Opens with Escape (anywhere), or with the
/// OPTIONS button in the main menu and lobby. It never pauses the game (it's online), but it freezes your own tank.
public partial class MainMenuUI
{
    public static bool OptionsOpen { get; private set; }

    GameObject optRoot, optButtonRoot;
    Text musicPct, sfxPct;
    float lastTick;

    void UpdateOptions(NetworkManager nm)
    {
        bool connected = nm != null && (nm.IsServer || nm.IsClient);

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) SetOptions(!OptionsOpen, nm);
        if (OptionsOpen && optRoot == null) SetOptions(true, nm);

        // The options button in the corner of the main menu and the lobby (in a match, Escape is the way in)
        bool showButton = !OptionsOpen && (!connected || (LobbyOpen && transTimer < 0f));
        if (showButton && optButtonRoot == null)
        {
            InitAssets();
            optButtonRoot = NewCanvas("Options Button", 520);
            MakeButton("OPTIONS", new Vector2(685, 455), Steel, () => SetOptions(true, NetworkManager.Singleton), optButtonRoot.transform);
        }
        if (optButtonRoot != null && optButtonRoot.activeSelf != showButton) optButtonRoot.SetActive(showButton);
    }

    void SetOptions(bool open, NetworkManager nm)
    {
        if (optRoot != null) { Destroy(optRoot); optRoot = null; }
        RetroStyle.SetUiMode(this, open);   // options text is always drawn with the Industrial colours, like the cards
        OptionsOpen = open;
        if (open) BuildOptions(nm);
    }

    void BuildOptions(NetworkManager nm)
    {
        InitAssets();
        bool connected = nm != null && (nm.IsServer || nm.IsClient);
        optRoot = NewCanvas("Options", 700);
        var parent = optRoot.transform;

        // Dim everything behind (and block clicks on it)
        var dim = Box(parent, "Dim", Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.02f, LobbyOpen || !connected ? 0f : 0.45f));   // no dim over the menu and lobby (the shader posterizes it into mud); a light one over the arena: a heavy one flattens the arena behind (the shader finds its neon edges from contrast)
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        // Wide enough to cover the lobby cards behind it, but it stops above the START / CANCEL buttons (their top edge is at y -402): x +-650, y 420 down to -385
        var border = Box(parent, "Panel", new Vector2(0, 17.5f), new Vector2(1300, 805), new Color(Khaki.r, Khaki.g, Khaki.b, 0.7f));
        border.sprite = round; border.type = Image.Type.Sliced;
        var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(1288, 793), new Color(0.07f, 0.08f, 0.05f, 1f));
        fill.sprite = round; fill.type = Image.Type.Sliced;

        var title = AddText(Rect(parent, "Title", new Vector2(0, 320), new Vector2(1000, 120)), "OPTIONS", 110, FontStyle.Bold, Color.white);
        var ol = title.gameObject.AddComponent<Outline>(); ol.effectColor = OutlineFor(title.color); ol.effectDistance = new Vector2(4, -4);
        Box(parent, "Divider", new Vector2(0, 250), new Vector2(200, 8), new Color(Amber.r, Amber.g, Amber.b, 0.8f)).sprite = round;

        musicPct = SliderRow(parent, "MUSIC", 110, GameAudio.Music, Khaki, v => GameAudio.Music = v);
        sfxPct = SliderRow(parent, "SOUNDS", -40, GameAudio.Sfx, Amber, v =>
        {
            GameAudio.Sfx = v;
            if (Time.unscaledTime - lastTick > 0.18f) { lastTick = Time.unscaledTime; Sfx.Back(); }   // so you can hear the level
        });

        MakeButton("RESUME", new Vector2(0, -190), Khaki, () => SetOptions(false, NetworkManager.Singleton), parent);
        if (connected) MakeButton("LEAVE GAME", new Vector2(0, -310), Rust, () => { SetOptions(false, null); NetworkManager.Singleton?.Shutdown(); }, parent);
        else MakeButton("QUIT GAME", new Vector2(0, -310), Rust, QuitGame, parent);
    }

    static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// A label, a draggable slider and a percentage. Returns the percentage text (kept up to date by the slider).
    Text SliderRow(Transform parent, string label, float y, float value, Color color, Action<float> onChange)
    {
        var l = AddText(Rect(parent, label, new Vector2(-380, y), new Vector2(300, 80)), label, 54, FontStyle.Bold, color);
        l.alignment = TextAnchor.MiddleLeft;

        var track = Box(parent, label + " Slider", new Vector2(70, y), new Vector2(560, 36), new Color(1, 1, 1, 0.16f));
        track.sprite = round; track.type = Image.Type.Sliced; track.raycastTarget = true;

        var fillArea = Rect(track.transform, "Fill Area", Vector2.zero, Vector2.zero);
        Stretch(fillArea);
        var fillImg = Box(fillArea, "Fill", Vector2.zero, Vector2.zero, color);
        fillImg.sprite = round; fillImg.type = Image.Type.Sliced;

        var handleArea = Rect(track.transform, "Handle Area", Vector2.zero, Vector2.zero);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(30, 0); handleArea.offsetMax = new Vector2(-30, 0);
        var handle = Box(handleArea, "Handle", Vector2.zero, new Vector2(60, 60), Color.white);
        handle.sprite = Fx.Circle; handle.raycastTarget = true;

        var pct = AddText(Rect(parent, label + " Value", new Vector2(440, y), new Vector2(170, 80)), "", 54, FontStyle.Bold, Color.white);

        var s = track.gameObject.AddComponent<Slider>();
        s.fillRect = fillImg.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0f; s.maxValue = 1f;
        s.SetValueWithoutNotify(value);
        pct.text = Mathf.RoundToInt(value * 100f) + "%";
        s.onValueChanged.AddListener(v => { pct.text = Mathf.RoundToInt(v * 100f) + "%"; onChange(v); });
        return pct;
    }
}
