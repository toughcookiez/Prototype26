using UnityEngine;
using UnityEngine.InputSystem;

/// Drives the "Hidden/Retro" full-screen shader (added to the 2D renderer by Editor/RetroSetup.cs).
/// Each biome gets its own tint, neon edge colour and overlay. Press F2 to toggle the look on and off.
public class RetroStyle : MonoBehaviour
{
    static RetroStyle instance;

    struct Look
    {
        public float height, levels;
        public Color tint, edge;
        public float tintAmount, edgeStrength, shimmer, frost, grime, snow;
    }

    // Order matches Levels.Industrial, Desert, Ice, Castle
    static readonly Look[] Looks =
    {
        new Look { height = 270, levels = 8,  tint = new Color(0.85f, 0.97f, 1.15f), tintAmount = 0.35f, edge = new Color(0.20f, 0.90f, 1.00f), edgeStrength = 0.9f, grime = 1f },     // Industrial: cold cyan, grimy
        new Look { height = 270, levels = 8,  tint = new Color(1.15f, 0.95f, 0.75f), tintAmount = 0.35f, edge = new Color(1.00f, 0.55f, 0.15f), edgeStrength = 0.8f, shimmer = 1f },   // Desert: warm, heat haze
        new Look { height = 270, levels = 10, tint = new Color(0.85f, 1.00f, 1.20f), tintAmount = 0.30f, edge = new Color(0.45f, 0.90f, 1.00f), edgeStrength = 0.8f, snow = 1f },     // Ice: falling snow
        new Look { height = 270, levels = 7,  tint = new Color(1.05f, 0.82f, 1.20f), tintAmount = 0.40f, edge = new Color(1.00f, 0.30f, 0.90f), edgeStrength = 1.0f, grime = 0.6f },  // Castle: purple, magenta neon
    };

    static readonly int On = Shader.PropertyToID("_RetroOn"), Height = Shader.PropertyToID("_RetroHeight"), Levels = Shader.PropertyToID("_RetroLevels"),
        Tint = Shader.PropertyToID("_RetroTint"), Edge = Shader.PropertyToID("_RetroEdge"), Shimmer = Shader.PropertyToID("_RetroShimmer"),
        Frost = Shader.PropertyToID("_RetroFrost"), Grime = Shader.PropertyToID("_RetroGrime"), Snow = Shader.PropertyToID("_RetroSnow");

    // Main menu and lobby: drab olive/khaki, with only a faint edge glow (no neon)
    static readonly Look MenuLook = new Look
    {
        height = 270, levels = 8, tint = new Color(1.05f, 1.02f, 0.80f), tintAmount = 0.30f,
        edge = new Color(0.80f, 0.74f, 0.45f), edgeStrength = 0.22f, grime = 1f
    };

    static bool uiMode, menuMode;

    /// True while the main menu or lobby is up: they use the olive-drab look instead of the biome's neon one.
    public static void SetMenuMode(bool on)
    {
        if (menuMode == on) return;
        menuMode = on;
        if (instance != null) instance.Apply();
    }

    static readonly System.Collections.Generic.HashSet<object> pins = new System.Collections.Generic.HashSet<object>();

    /// Pin the Industrial look while any screen needs it (card picker, options menu), so their text reads the same in every
    /// biome. Each screen pins with itself as the owner; the biome look returns when nobody is pinning any more.
    public static void SetUiMode(object owner, bool on)
    {
        if (on) pins.Add(owner); else pins.Remove(owner);
        bool want = pins.Count > 0;
        if (uiMode == want) return;
        uiMode = want;
        if (instance != null) instance.Apply();
    }

    bool enabledLook = true;
    int biome = 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<RetroStyle>() != null) return;
        new GameObject("Retro Style").AddComponent<RetroStyle>();
    }

    void Awake() { instance = this; uiMode = false; menuMode = false; pins.Clear(); Apply(); }   // (reset: statics survive between play sessions)

    /// Called by ArenaTheme whenever the biome changes.
    public static void SetBiome(int index)
    {
        if (instance == null) return;
        instance.biome = Mathf.Clamp(index, 0, Looks.Length - 1);
        instance.Apply();
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame) { enabledLook = !enabledLook; Apply(); }
    }

    void Apply()
    {
        var l = menuMode ? MenuLook : uiMode ? Looks[0] : Looks[biome];   // card screen: always the Industrial look, whatever the biome
        Shader.SetGlobalFloat(On, enabledLook ? 1f : 0f);
        Shader.SetGlobalFloat(Height, l.height);
        Shader.SetGlobalFloat(Levels, l.levels);
        Shader.SetGlobalVector(Tint, new Vector4(l.tint.r, l.tint.g, l.tint.b, l.tintAmount));
        Shader.SetGlobalVector(Edge, new Vector4(l.edge.r, l.edge.g, l.edge.b, l.edgeStrength));
        Shader.SetGlobalFloat(Shimmer, l.shimmer);
        Shader.SetGlobalFloat(Frost, l.frost);
        Shader.SetGlobalFloat(Grime, l.grime);
        Shader.SetGlobalFloat(Snow, l.snow);
    }

    void OnDestroy() { Shader.SetGlobalFloat(On, 0f); }
}
