using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// The main menu, shown until a game is hosted or joined. Built in code, in a retro military style: an olive-drab tactical map
/// with a slow radar sweep, hazard-stripe bands, a stencilled title plate, hard-edged chamfered steel buttons, and two little
/// tanks trading shots on a ground line in front of it all.
public partial class MainMenuUI : MonoBehaviour
{
    // Olive-drab palette. (Khaki is the main UI colour, Amber the warning/accent, Rust the alarm/leave colour.)
    static readonly Color Khaki = new Color(0.84f, 0.80f, 0.58f);
    static readonly Color Amber = new Color(0.96f, 0.67f, 0.16f);
    static readonly Color Rust = new Color(0.85f, 0.35f, 0.24f);
    static readonly Color Steel = new Color(0.62f, 0.65f, 0.55f);
    static readonly Color Plate = new Color(0.09f, 0.10f, 0.07f, 0.95f);   // dark olive steel plate
    static readonly Color Radar = new Color(0.50f, 0.80f, 0.36f);          // radar phosphor green
    static readonly Color Ink = new Color(0.07f, 0.08f, 0.05f);            // near-black olive, for text on light plates

    class TankArt { public RectTransform root, body; public Image flash; public float dir, recoil; public Color color; }
    class Bullet { public RectTransform rt; public float vx, trail; public Color color; }
    class Trail { public RectTransform rt; public Image img; public float life; }

    NetworkUI net;
    GameObject root;
    bool built;
    Font font;
    Sprite round, glow, gradient, solidGradient;
    InputField address;

    RectTransform fxRoot, titleRect;
    RectTransform[] menuBackdrop;
    readonly List<TankArt> tanks = new List<TankArt>();
    readonly List<Bullet> bullets = new List<Bullet>();
    readonly List<Trail> trails = new List<Trail>();
    float fireTimer = 0.8f;
    int nextShooter;

    void Awake() { net = GetComponent<NetworkUI>(); OptionsOpen = false; }   // (statics survive between play sessions)

    void Update()
    {
        var nm = NetworkManager.Singleton;
        bool show = nm != null && !nm.IsClient && !nm.IsServer;
        if (show && !built) Build();
        if (root != null && root.activeSelf != show) root.SetActive(show);
        if (show && root != null) Animate();

        UpdateLobby(nm);
        RetroStyle.SetMenuMode(show || LobbyOpen);   // olive-drab screen look on the menu and lobby
        UpdateScoreAndGameOver(nm);   // (in MainMenuUI.GameOver.cs)
        UpdateOptions(nm);            // (in MainMenuUI.Options.cs)
    }

    void InitAssets()
    {
        if (font != null) return;
        EnsureEventSystem();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        round = RoundSprite;   // (a chamfered steel plate: the name is a leftover from the rounded look)
        glow = MakeGlow(128);  // only used for the muzzle flash now
        solidGradient = SolidGradientSprite;   // opaque, for the lobby
        gradient = MakeGradient(new Color(0.07f, 0.08f, 0.05f, 0.90f), new Color(0.04f, 0.05f, 0.03f, 0.90f));   // translucent: the arena shows through
    }

    /// New full-screen canvas drawn by the game camera (so the retro shader applies).
    /// Added to every UI canvas order. Game sprites and particles use orders below 20, so UI is always drawn over them.
    public const int UiBase = 1000;


    GameObject NewCanvas(string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        if (Camera.main != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 5f;
        }
        else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = UiBase + order;   // always above every game sprite and particle
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        return go;
    }

    // ---------------------------------------------------------------- Build

    void Build()
    {
        built = true;
        InitAssets();

        root = new GameObject("Main Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        if (Camera.main != null)
        {
            // Drawn by the game camera, so the retro shader (pixelation, posterize, neon edges, bloom) treats it like the arena
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 5f;
        }
        else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = UiBase + 500;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Background: dark olive, a tactical map grid with a radar sweep, and hazard-stripe bands top and bottom
        var bg = Box(root.transform, "Background", Vector2.zero, Vector2.zero, Color.white);
        Stretch(bg.rectTransform);
        bg.sprite = gradient;
        menuBackdrop = Backdrop(root.transform, Radar);
        BuildFrame(root.transform);

        fxRoot = Rect(root.transform, "Fx", Vector2.zero, Vector2.zero);

        // Title: stencilled on a dark steel plate with a khaki frame, corner bolts and a label strip underneath
        titleRect = Rect(root.transform, "Title Group", new Vector2(0, 290), Vector2.zero);
        var frame = Box(titleRect, "Frame", new Vector2(0, 0), new Vector2(800, 240), Khaki);
        frame.sprite = round; frame.type = Image.Type.Sliced;
        var plate = Box(frame.transform, "Plate", Vector2.zero, new Vector2(782, 222), Plate);
        plate.sprite = round; plate.type = Image.Type.Sliced;
        foreach (var sx in new[] { -1f, 1f })
            foreach (var sy in new[] { -1f, 1f })
                Box(plate.transform, "Bolt", new Vector2(sx * 355f, sy * 93f), Vector2.one * 18f, Steel);

        var title = AddText(Rect(titleRect, "Title", new Vector2(0, 8), new Vector2(760, 200)),
            $"<color=#{ColorUtility.ToHtmlStringRGB(Amber)}>T.<size=28> </size>A.N.K</color>",
            180, FontStyle.Bold, Color.white);
        title.material = null;   // the game title keeps the normal look (all other text uses the RetroText shader)
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.8f); shadow.effectDistance = new Vector2(8, -8);   // hard offset shadow, no blur
        var outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.03f, 0.04f, 0.02f, 1f); outline.effectDistance = new Vector2(4, -4);

        // Buttons (JOIN GAME opens the lobby code window, built last below so it draws on top)
        MakeButton("FIND MATCH", new Vector2(0, 60), Amber, FindMatch);
        MakeButton("HOST GAME", new Vector2(0, -60), Khaki, () => net?.Host());
        MakeButton("JOIN GAME", new Vector2(0, -180), Khaki, OpenJoinWindow);
        MakeButton("QUIT", new Vector2(0, -300), Steel, Quit);

        var hint = Rect(root.transform, "Hint", new Vector2(0, -515), new Vector2(1700, 50));
        AddText(hint, "WASD MOVE  |  MOUSE AIM  |  CLICK FIRE  |  SHIFT DASH", 40, FontStyle.Bold, new Color(Khaki.r, Khaki.g, Khaki.b, 0.7f));
        var ver = Rect(root.transform, "Version", new Vector2(820, -492), new Vector2(240, 44));
        AddText(ver, "REV 0.1", 36, FontStyle.Bold, new Color(Khaki.r, Khaki.g, Khaki.b, 0.5f)).alignment = TextAnchor.MiddleRight;
        var tag = Rect(root.transform, "Sector", new Vector2(-760, -492), new Vector2(500, 44));
        AddText(tag, "SECTOR 07 // GRID 4F", 36, FontStyle.Bold, new Color(Khaki.r, Khaki.g, Khaki.b, 0.5f)).alignment = TextAnchor.MiddleLeft;

        BuildJoinWindow();
    }

    GameObject joinWindow;

    /// The lobby code window: a dimmed screen with a steel panel holding the code field, a JOIN and a CANCEL button.
    void BuildJoinWindow()
    {
        var dim = Box(root.transform, "Join Window", Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0f));   // no dimming: the retro shader posterizes the screen, so darkening the menu behind makes it look muddy
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;   // (invisible, but) blocks the menu buttons behind it
        joinWindow = dim.gameObject;

        // Sits low on the screen, so it covers all the menu buttons (not the title)
        var shift = new Vector2(0, -125);
        var frame = Box(dim.transform, "Frame", shift, new Vector2(700, 560), Khaki);
        frame.sprite = round; frame.type = Image.Type.Sliced;
        var plate = Box(frame.transform, "Plate", Vector2.zero, new Vector2(682, 542), Plate);
        plate.sprite = round; plate.type = Image.Type.Sliced;
        AddText(Rect(dim.transform, "Heading", new Vector2(0, 200) + shift, new Vector2(640, 80)), "JOIN GAME", 70, FontStyle.Bold, Amber);

        BuildAddressField(new Vector2(0, 80) + shift, dim.transform);
        MakeButton("JOIN", new Vector2(0, -40) + shift, Amber, TryJoin, dim.transform);
        MakeButton("CANCEL", new Vector2(0, -150) + shift, Steel, CloseJoinWindow, dim.transform);
        joinWindow.SetActive(false);
    }

    void OpenJoinWindow()
    {
        joinWindow.SetActive(true);
        address.text = "";
        address.ActivateInputField();
    }

    void CloseJoinWindow()
    {
        joinWindow.SetActive(false);
        address.DeactivateInputField();
    }

    /// Hazard-stripe bands along the top and bottom edges, and khaki corner brackets (shared by the menu and the lobby).
    void BuildFrame(Transform parent)
    {
        foreach (var y in new[] { 528f, -528f })
        {
            var band = Box(parent, "Hazard Stripes", new Vector2(0, y), new Vector2(1920, 24), Color.white);
            band.sprite = HazardSprite; band.type = Image.Type.Tiled;
        }
        foreach (var sx in new[] { -1f, 1f })
            foreach (var sy in new[] { -1f, 1f })
            {
                var c = new Vector2(sx * 920f, sy * 490f);
                var col = new Color(Khaki.r, Khaki.g, Khaki.b, 0.7f);
                Box(parent, "Bracket H", c - new Vector2(sx * 30f, 0), new Vector2(70, 8), col);
                Box(parent, "Bracket V", c - new Vector2(0, sy * 30f), new Vector2(8, 70), col);
            }
    }

    /// Text drawn flat on a plate of the given colour: no outline (the one AddText adds is matched to the plate so it disappears).
    Text StripText(RectTransform r, string text, int size, Color color, Color plate)
    {
        var t = AddText(r, text, size, FontStyle.Bold, color);
        t.color = color;   // (AddText lightens dark colours; keep it dark)
        var ol = t.GetComponent<Outline>();
        if (ol != null) ol.effectColor = plate;
        return t;
    }

    /// A hard-edged steel button: a coloured frame around a dark plate, two lamps that show on hover, and an
    /// hover state (plate fills with steel, text brightens). Every button in the game uses this.
    void MakeButton(string label, Vector2 pos, Color color, Action onClick, Transform parent = null)
    {
        parent = parent != null ? parent : root.transform;

        var border = Box(parent, label, pos, new Vector2(520, 96), color);
        border.sprite = round; border.type = Image.Type.Sliced; border.raycastTarget = true;
        var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(508, 84), Plate);
        fill.sprite = round; fill.type = Image.Type.Sliced;
        var textRect = Rect(fill.transform, "Label", Vector2.zero, new Vector2(508, 84));
        var text = AddText(textRect, label, 60, FontStyle.Bold, Khaki);   // same label colour on every button; only the frame/hover colour differs

        // Two small squares at the ends light up on hover (like selector lamps)
        var lampL = Box(fill.transform, "Lamp L", new Vector2(-232, 0), Vector2.one * 16f, color);
        var lampR = Box(fill.transform, "Lamp R", new Vector2(232, 0), Vector2.one * 16f, color);
        lampL.color = lampR.color = new Color(color.r, color.g, color.b, 0f);

        border.gameObject.AddComponent<MenuButton>().Init(fill, text, lampL, lampR, color, Plate, Khaki, onClick);
    }

    /// A square icon button (two sheets of paper) that copies the text to the clipboard and flashes "COPIED!" under itself.
    void MakeCopyButton(Transform parent, Vector2 pos, string copyText)
    {
        var border = Box(parent, "Copy Code", pos, new Vector2(96, 96), Khaki);
        border.sprite = round; border.type = Image.Type.Sliced; border.raycastTarget = true;
        var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(84, 84), Plate);
        fill.sprite = round; fill.type = Image.Type.Sliced;

        // Icon: the back sheet shows only its top and left edges, the front sheet is solid with three lines of "text" on it
        Box(fill.transform, "Back Top", new Vector2(-7, 26.5f), new Vector2(36, 5), Khaki);
        Box(fill.transform, "Back Left", new Vector2(-22.5f, 7), new Vector2(5, 44), Khaki);
        Box(fill.transform, "Front", new Vector2(7, -7), new Vector2(36, 44), Khaki);
        foreach (var dy in new[] { 9f, -1f, -11f })
            Box(fill.transform, "Line", new Vector2(7, -7 + dy), new Vector2(22, 4), Ink);

        var done = AddText(Rect(parent, "Copied", pos + new Vector2(0, -74), new Vector2(240, 44)), "COPIED!", 36, FontStyle.Bold, Amber);
        done.gameObject.SetActive(false);

        // MenuButton wants a label and two lamps; this button has no use for them, so give it hidden stand-ins
        var dummy = AddText(Rect(fill.transform, "Unused", Vector2.zero, Vector2.zero), "", 10, FontStyle.Normal, Khaki);
        var lampL = Box(fill.transform, "Lamp L", Vector2.zero, Vector2.zero, Khaki);
        var lampR = Box(fill.transform, "Lamp R", Vector2.zero, Vector2.zero, Khaki);
        border.gameObject.AddComponent<MenuButton>().Init(fill, dummy, lampL, lampR, Khaki, Plate, Khaki, () =>
        {
            GUIUtility.systemCopyBuffer = copyText;
            StopCoroutine(nameof(HideCopied));
            copiedLabel = done; done.gameObject.SetActive(true);
            StartCoroutine(nameof(HideCopied));
        });
    }

    Text copiedLabel;
    System.Collections.IEnumerator HideCopied()
    {
        yield return new WaitForSecondsRealtime(1.5f);
        if (copiedLabel != null) copiedLabel.gameObject.SetActive(false);
    }

    void BuildAddressField(Vector2 pos, Transform parent)
    {
        var border = Box(parent, "Address", pos, new Vector2(520, 80), new Color(Steel.r, Steel.g, Steel.b, 0.5f));
        border.sprite = round; border.type = Image.Type.Sliced; border.raycastTarget = true;
        addressBorder = border;
        var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(508, 68), new Color(0.05f, 0.06f, 0.04f, 0.97f));
        fill.sprite = round; fill.type = Image.Type.Sliced;
        addressFill = fill;

        var textRect = Rect(fill.transform, "Text", Vector2.zero, new Vector2(480, 72));
        var text = AddText(textRect, "", 48, FontStyle.Bold, Khaki);
        text.supportRichText = false;
        var phRect = Rect(fill.transform, "Placeholder", Vector2.zero, new Vector2(480, 72));
        var placeholder = AddText(phRect, "ENTER LOBBY CODE", 40, FontStyle.Bold, new Color(Khaki.r, Khaki.g, Khaki.b, 0.35f));
        addressPlaceholder = placeholder;

        address = border.gameObject.AddComponent<InputField>();
        address.transition = Selectable.Transition.None;
        address.targetGraphic = border;
        address.textComponent = text;
        address.placeholder = placeholder;
        address.lineType = InputField.LineType.SingleLine;
        address.characterLimit = 21;
        address.caretColor = Amber;
        address.caretWidth = 5;            // thick enough to survive the pixelating shader
        address.customCaretColor = true;
        address.onValidateInput = (s, i, c) => char.ToUpperInvariant(c);   // codes are upper case
        address.onSubmit.AddListener(s => TryJoin());
    }

    string invalidMsg = "INVALID CODE";

    /// Quick match over Steam. Without Steam there is nobody to match with, so say so in the code box.
    void FindMatch()
    {
        if (net == null) return;
        net.FindMatch(() => { invalidMsg = "STEAM REQUIRED"; invalidTimer = 1.5f; });
    }

    Text addressPlaceholder;
    Image addressBorder, addressFill;
    float invalidTimer, focusK;

    /// Join with the lobby code (or address) in the box; flashes "INVALID CODE" if it isn't one.
    void TryJoin()
    {
        if (SteamBackend.Ready && SteamBackend.LooksLikeCode(address.text)) { net?.JoinSteam(address.text, () => { address.text = ""; invalidMsg = "INVALID CODE"; invalidTimer = 1.5f; }); return; }
        if (LobbyCode.TryResolve(address.text, out string target)) { net?.Join(target); return; }
        address.text = "";
        invalidMsg = "INVALID CODE";
        invalidTimer = 1.5f;
    }

    TankArt MakeTank(Vector2 pos, float dir, Color color, Transform parent = null)
    {
        var t = new TankArt { dir = dir, color = color };
        t.root = Rect(parent != null ? parent : fxRoot, "Tank", pos, Vector2.zero);
        t.root.localScale = new Vector3(dir, 1f, 1f);   // faces right; scaling x by -1 turns it to face left

        // Exactly the Tank prefab, as flat squares: hull 1.2 x 0.95, treads 1.2 x 0.171 on its long edges (45% of the colour),
        // barrel 0.65 x 0.2 starting at the turret (70%), turret base 0.6 square (124%). One game unit = U canvas pixels.
        const float U = 110f;
        Color Shade(float k) => new Color(Mathf.Min(1f, color.r * k), Mathf.Min(1f, color.g * k), Mathf.Min(1f, color.b * k));

        t.body = Rect(t.root, "Body", Vector2.zero, Vector2.zero);
        Box(t.body, "Hull", Vector2.zero, new Vector2(1.2f, 0.95f) * U, color);
        Box(t.body, "Tread L", new Vector2(0, 0.475f * U), new Vector2(1.2f, 0.171f) * U, Shade(0.45f));
        Box(t.body, "Tread R", new Vector2(0, -0.475f * U), new Vector2(1.2f, 0.171f) * U, Shade(0.45f));
        Box(t.body, "Barrel", new Vector2(0.45f * U, 0), new Vector2(0.65f, 0.2f) * U, Shade(0.7f));
        Box(t.body, "Turret Base", Vector2.zero, Vector2.one * 0.6f * U, Shade(1.24f));
        t.flash = Glow(t.body, new Vector2(0.8f * U, 0), 150, new Color(1f, 0.9f, 0.7f, 0f)).GetComponent<Image>();
        return t;
    }

    void Rounded(Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var img = Box(parent, "Part", pos, size, color);
        img.sprite = round; img.type = Image.Type.Sliced;
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------- Lobby (waiting for the opponent, then the host starts)

    /// True while the lobby screen is up. Tanks ignore input then, and the debug UI stays hidden.
    public static bool LobbyOpen { get; private set; }

    GameObject lobbyRoot;
    CanvasGroup lobbyGroup;
    RectTransform[] lobbyBackdrop;
    RectTransform spinner, startHolder, cancelHolder;
    Image[] spinnerDots;
    Text waitingText, question, p2Status, subText;
    Image p2Border;
    TankArt p2Tank;
    bool lobbyHasCode;
    float lobbyFade, popTimer, countTimer;
    int lastCount;
    bool opponentShown;
    Text vsText;

    /// True on the main menu and in the lobby until the start transition begins (the music follows this).
    public static bool InMenuFlow { get; private set; }

    // ---- Start transition: blocks wipe in over the lobby, the level name shows, then the blocks wipe away to the arena
    const float CoverTime = 0.6f, HoldTime = 0.8f, RevealTime = 0.6f;
    const int TransCols = 20, TransRows = 12;
    const float BlockSize = 120f;
    GameObject transRoot;
    RectTransform[] blocks;
    Text transLevel;
    float transTimer = -1f;   // -1 = not running

    void StartTransition()
    {
        transTimer = 0f;
        if (transRoot != null) Destroy(transRoot);
        transRoot = NewCanvas("Transition", 600);
        var parent = transRoot.transform;

        blocks = new RectTransform[TransCols * TransRows];
        for (int r = 0; r < TransRows; r++)
            for (int c = 0; c < TransCols; c++)
            {
                float d = (c + r) / (float)(TransCols + TransRows - 2);
                var pos = new Vector2((c - (TransCols - 1) / 2f) * BlockSize, (r - (TransRows - 1) / 2f) * BlockSize);
                var img = Box(parent, "Block", pos, Vector2.one * (BlockSize + 4f), Color.Lerp(new Color(0.05f, 0.06f, 0.04f), new Color(0.12f, 0.13f, 0.08f), d));
                img.rectTransform.localScale = Vector3.zero;
                blocks[r * TransCols + c] = img.rectTransform;
            }

        // "LOADING..." shown while the screen is covered
        transLevel = AddText(Rect(parent, "Loading", Vector2.zero, new Vector2(1600, 200)), "LOADING", 130, FontStyle.Bold, Color.white);
        var shadow = transLevel.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.6f); shadow.effectDistance = new Vector2(0, -8);
        SetTransitionText(0f);

        Sfx.Dash();   // whoosh as it wipes in
    }

    void EndTransition()
    {
        if (transRoot != null) Destroy(transRoot);
        transRoot = null; blocks = null;
        transTimer = -1f;
    }

    void SetTransitionText(float alpha)
    {
        if (transLevel == null) return;
        var l = transLevel.color; l.a = alpha; transLevel.color = l;

        // 1, 2, 3 dots and round again (the unused dots are invisible so the word stays centred)
        int dots = 1 + (int)(Time.unscaledTime * 2.5f) % 3;
        transLevel.text = "LOADING" + new string('.', dots) + $"<color=#00000000>{new string('.', 3 - dots)}</color>";
    }

    void UpdateTransition()
    {
        if (transTimer < 0f) return;
        transTimer += Time.unscaledDeltaTime;
        float total = CoverTime + HoldTime + RevealTime;
        if (transTimer >= total) { EndTransition(); return; }
        if (blocks == null) return;

        for (int r = 0; r < TransRows; r++)
            for (int c = 0; c < TransCols; c++)
            {
                // Each block starts a little later the further it is from the top-left corner, so the wipe sweeps diagonally
                float d = (c + r) / (float)(TransCols + TransRows - 2);
                float scale;
                if (transTimer < CoverTime) scale = Ease((transTimer - d * 0.5f * CoverTime) / (0.5f * CoverTime));
                else if (transTimer < CoverTime + HoldTime) scale = 1f;
                else scale = 1f - Ease((transTimer - CoverTime - HoldTime - d * 0.5f * RevealTime) / (0.5f * RevealTime));
                blocks[r * TransCols + c].localScale = Vector3.one * scale;
            }

        // Level name fades in once covered and out just before the reveal
        float textIn = Mathf.Clamp01((transTimer - CoverTime) / 0.25f);
        float textOut = Mathf.Clamp01((transTimer - (CoverTime + HoldTime - 0.2f)) / 0.2f);
        SetTransitionText(textIn * (1f - textOut));
    }

    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    void UpdateLobby(NetworkManager nm)
    {
        var mm = MatchManager.Instance;
        bool connected = nm != null && (nm.IsServer || nm.IsClient);
        bool inGame = mm != null && mm.GameStarted.Value;

        // The match has started: play the transition (cover the screen, show the level, uncover the arena)
        if (inGame && LobbyOpen && transTimer < 0f) StartTransition();
        if (!inGame && transTimer >= 0f) EndTransition();   // the opponent left mid-transition
        UpdateTransition();

        // Input stays blocked until the arena starts being revealed; the lobby itself is hidden as soon as it is covered
        bool want = connected && (!inGame || (LobbyOpen && transTimer < CoverTime + HoldTime));
        bool visible = want && transTimer < CoverTime;

        if (want && !LobbyOpen)
        {
            // Opening: build a fresh screen for this role (host or joining player)
            if (lobbyRoot != null) Destroy(lobbyRoot);
            BuildLobby(nm);
            lobbyFade = 0f; popTimer = 0f; countTimer = 0f; lastCount = 0; opponentShown = false;
        }
        LobbyOpen = want;
        InMenuFlow = want && transTimer < 0f;
        if (lobbyRoot != null && lobbyRoot.activeSelf != visible) lobbyRoot.SetActive(visible);
        if (!visible || lobbyRoot == null) return;

        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        bool host = nm.IsServer;
        lobbyFade = Mathf.MoveTowards(lobbyFade, 1f, dt * 4f);
        lobbyGroup.alpha = lobbyFade;

        AnimateBackdrop(lobbyBackdrop);

        int dots = (int)(t * 2.5f) % 4;
        string Dots() => new string('.', dots) + $"<color=#00000000>{new string('.', 3 - dots)}</color>";

        // 3-2-1 in the middle (replaces "VS"), then "GO!" while the screen fades out
        int count = mm != null ? mm.Countdown.Value : 0;
        bool busy = count > 0 || inGame;
        if (count != lastCount) { lastCount = count; countTimer = 0f; if (count > 0) Sfx.Countdown(count); else if (inGame) Sfx.Countdown(0); }
        countTimer += dt;
        if (busy)
        {
            float k = Mathf.Clamp01(countTimer / 0.35f);
            float pulse = Mathf.Lerp(1.7f, 1f, 1f - (1f - k) * (1f - k));
            vsText.text = inGame ? "GO!" : count.ToString();
            vsText.fontSize = 220;
            vsText.color = inGame ? new Color(0.4f, 1f, 0.5f) : Khaki;
            vsText.rectTransform.localScale = Vector3.one * pulse;
        }
        else
        {
            vsText.text = "VS"; vsText.fontSize = 110;
            vsText.color = Contrast(new Color(1, 1, 1, 0.8f));
            vsText.rectTransform.localScale = Vector3.one;
        }

        if (!host)
        {
            waitingText.text = busy ? "GET READY!" : (nm.IsConnectedClient ? "WAITING FOR HOST TO START" : "CONNECTING") + Dots();
            if (busy) subText.text = "";
            return;
        }

        bool opp = nm.ConnectedClientsIds.Count >= 2;
        if (opp != opponentShown)
        {
            opponentShown = opp; popTimer = 0f;
            if (opp) Sfx.Back();
        }
        if (opp) popTimer += dt;

        // The Start button only exists once there's someone to play against; Cancel slides over to make room
        startHolder.gameObject.SetActive(opp && !busy);
        var cp = cancelHolder.anchoredPosition;
        cancelHolder.anchoredPosition = new Vector2(Mathf.Lerp(cp.x, opp ? 290f : 0f, dt * 10f), cp.y);

        var p2Color = TankController.ColorFor(1);
        spinner.gameObject.SetActive(!opp);
        question.gameObject.SetActive(!opp);
        p2Tank.root.gameObject.SetActive(opp);

        if (!opp)
        {
            waitingText.text = "WAITING FOR OPPONENT" + Dots();
            waitingText.color = Color.white;
            subText.text = lobbyHasCode ? "LOBBY CODE:" : "LOBBY ADDRESS:";
            p2Status.text = "WAITING..."; p2Status.color = Contrast(new Color(1, 1, 1, 0.45f));
            p2Border.color = new Color(Steel.r, Steel.g, Steel.b, 0.5f);

            // Dots chasing each other round the empty card
            for (int i = 0; i < spinnerDots.Length; i++)
            {
                float a = t * 3.2f - i * 0.38f;
                float k = i / (float)spinnerDots.Length;
                spinnerDots[i].rectTransform.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 95f;
                spinnerDots[i].color = new Color(1, 1, 1, 0.9f * (1f - k));
                spinnerDots[i].rectTransform.localScale = Vector3.one * (1f - k * 0.6f);
            }
            question.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t * 3f) * 0.06f);
        }
        else
        {
            waitingText.text = "OPPONENT JOINED!";
            waitingText.color = Color.Lerp(waitingText.color, p2Color, dt * 8f);
            subText.text = "PRESS START WHEN YOU ARE READY";
            p2Status.text = "READY"; p2Status.color = p2Color;
            p2Border.color = p2Color;
            float pop = Mathf.Clamp01(popTimer / 0.3f);
            p2Tank.root.localScale = new Vector3(-1f, 1f, 1f) * (pop * (1f + Mathf.Sin(pop * Mathf.PI) * 0.25f));
        }

        if (busy)
        {
            waitingText.text = "GET READY!";
            waitingText.color = Color.white;
            subText.text = "";
        }
    }

    void BuildLobby(NetworkManager nm)
    {
        InitAssets();
        bool host = nm.IsServer;
        var p1Color = TankController.ColorFor(0);
        var p2Color = TankController.ColorFor(1);
        var grey = new Color(Steel.r, Steel.g, Steel.b, 0.5f);

        lobbyRoot = NewCanvas("Lobby", 450);
        lobbyGroup = lobbyRoot.AddComponent<CanvasGroup>();
        var parent = lobbyRoot.transform;

        // Same backdrop as the menu
        var bg = Box(parent, "Background", Vector2.zero, Vector2.zero, Color.white);
        Stretch(bg.rectTransform);
        bg.sprite = solidGradient;   // fully opaque: the level behind must not show through
        bg.raycastTarget = true;     // clicks don't reach anything behind the lobby
        lobbyBackdrop = Backdrop(parent, Radar);
        BuildFrame(parent);

        // Heading
        waitingText = AddText(Rect(parent, "Waiting", new Vector2(0, 360), new Vector2(1700, 120)), "", 80, FontStyle.Bold, Color.white);
        var shadow = waitingText.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.55f); shadow.effectDistance = new Vector2(0, -8);
        subText = AddText(Rect(parent, "Sub", new Vector2(0, 290), new Vector2(1500, 60)),
            host ? "" : "THE HOST WILL START THE MATCH", 40, FontStyle.Bold, new Color(1, 1, 1, 0.6f));

        if (host)
        {
            // The lobby code to share (or the plain address when this machine's address can't be turned into a code)
            bool steamCode = SteamBackend.LobbyCode != null;   // hosting through Steam: the code is the Steam lobby's
            string ip = steamCode ? "" : LobbyCode.LocalIp();
            string code = SteamBackend.LobbyCode;
            lobbyHasCode = steamCode || LobbyCode.TryEncode(ip, out code);
            string shown = lobbyHasCode ? code : ip + ":" + (net != null ? net.Port : (ushort)7777);
            var pill = Box(parent, "Code Pill", new Vector2(0, 210), new Vector2(760, 96), Khaki);
            pill.sprite = round; pill.type = Image.Type.Sliced;
            var pillFill = Box(pill.transform, "Fill", Vector2.zero, new Vector2(748, 84), Plate);
            pillFill.sprite = round; pillFill.type = Image.Type.Sliced;
            var codeText = AddText(Rect(pillFill.transform, "Text", Vector2.zero, new Vector2(740, 84)), shown, lobbyHasCode ? 84 : 64, FontStyle.Bold, Khaki);
            if (lobbyHasCode) codeText.text = string.Join(" ", shown.ToCharArray());   // spaced out so it is easy to read out loud
            MakeCopyButton(parent, new Vector2(444, 210), shown);
        }

        // Player cards
        Image b1, b2; Text s1, s2;
        var card1 = BuildCard(parent, new Vector2(-380, -140), "PLAYER 1", p1Color, true, out b1, out s1);
        var card2 = BuildCard(parent, new Vector2(380, -140), "PLAYER 2", host ? grey : p2Color, !host, out b2, out s2);
        s1.text = host ? "YOU - READY" : "HOST - READY"; s1.color = p1Color;
        MakeTank(new Vector2(0, 10), 1f, p1Color, card1);
        var tank2 = MakeTank(new Vector2(0, 10), -1f, p2Color, card2);

        if (host)
        {
            p2Border = b2; p2Status = s2; p2Tank = tank2;
            p2Tank.root.gameObject.SetActive(false);
            question = AddText(Rect(card2, "Question", new Vector2(0, -10), new Vector2(220, 190)), "?", 150, FontStyle.Bold, new Color(1, 1, 1, 0.35f));
            spinner = Rect(card2, "Spinner", new Vector2(0, -10), Vector2.zero);
            spinnerDots = new Image[10];
            for (int i = 0; i < spinnerDots.Length; i++)
            {
                spinnerDots[i] = Box(spinner, "Dot", Vector2.zero, Vector2.one * 14f, Color.white);
                spinnerDots[i].sprite = round; spinnerDots[i].type = Image.Type.Sliced;
            }
        }
        else { s2.text = "YOU - READY"; s2.color = p2Color; }

        vsText = AddText(Rect(parent, "VS", new Vector2(0, -140), new Vector2(320, 300)), "VS", 110, FontStyle.Bold, new Color(1, 1, 1, 0.8f));
        var vsShadow = vsText.gameObject.AddComponent<Shadow>();
        vsShadow.effectColor = new Color(0, 0, 0, 0.5f); vsShadow.effectDistance = new Vector2(0, -6);

        // Buttons (each in a holder so they can be moved or hidden as a unit)
        if (host)
        {
            startHolder = Rect(parent, "Start Holder", new Vector2(-290, -450), Vector2.zero);
            MakeButton("START GAME", Vector2.zero, Khaki, () => MatchManager.Instance?.ServerStartGame(), startHolder);
            startHolder.gameObject.SetActive(false);
        }
        cancelHolder = Rect(parent, "Cancel Holder", new Vector2(0, -450), Vector2.zero);
        MakeButton(host ? "CANCEL" : "LEAVE", Vector2.zero, Steel, () => NetworkManager.Singleton?.Shutdown(), cancelHolder);
    }

    RectTransform BuildCard(Transform parent, Vector2 pos, string title, Color color, bool filled, out Image border, out Text status)
    {
        border = Box(parent, title, pos, new Vector2(460, 400), color);
        border.sprite = round; border.type = Image.Type.Sliced;
        var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(448, 388), Plate);
        fill.sprite = round; fill.type = Image.Type.Sliced;
        AddText(Rect(fill.transform, "Title", new Vector2(0, 150), new Vector2(420, 70)), title, 56, FontStyle.Bold, filled ? color : new Color(1, 1, 1, 0.5f));
        Box(fill.transform, "Line", new Vector2(0, 108), new Vector2(380, 4), new Color(1, 1, 1, 0.15f));
        status = AddText(Rect(fill.transform, "Status", new Vector2(0, -145), new Vector2(420, 70)), "", 50, FontStyle.Bold, color);
        return Rect(fill.transform, "Content", Vector2.zero, Vector2.zero);
    }

    // ---------------------------------------------------------------- Animation

    void Animate()
    {
        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;

        address.interactable = !OptionsOpen;   // no typing into the join window behind the options window

        // The code box lights up while you are typing in it
        focusK = Mathf.MoveTowards(focusK, address.isFocused ? 1f : 0f, dt * 8f);
        addressBorder.color = Color.Lerp(new Color(Steel.r, Steel.g, Steel.b, 0.5f), Amber, focusK);
        addressFill.color = Color.Lerp(new Color(0.05f, 0.06f, 0.04f, 0.97f), new Color(0.13f, 0.12f, 0.05f, 0.98f), focusK);
        
        invalidTimer = Mathf.Max(0f, invalidTimer - dt);
        addressPlaceholder.text = invalidTimer > 0f ? invalidMsg : "ENTER LOBBY CODE";
        // The hint disappears as soon as you click into the box (except the red "invalid" flash)
        addressPlaceholder.color = invalidTimer > 0f ? Rust
            : address.isFocused ? new Color(Khaki.r, Khaki.g, Khaki.b, 0f) : new Color(Khaki.r, Khaki.g, Khaki.b, 0.35f);

        if (joinWindow != null && joinWindow.activeSelf && UnityEngine.InputSystem.Keyboard.current != null
            && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) CloseJoinWindow();

        AnimateBackdrop(menuBackdrop);


        // The tanks take turns shooting
        fireTimer -= dt;
        if (fireTimer <= 0f && tanks.Count > 0)
        {
            fireTimer = 1.5f;
            Fire(tanks[nextShooter]);
            nextShooter = 1 - nextShooter;
        }

        foreach (var tank in tanks)
        {
            tank.recoil = Mathf.MoveTowards(tank.recoil, 0f, dt * 5f);
            tank.body.anchoredPosition = new Vector2(-tank.recoil * 14f, 0);
            tank.flash.color = new Color(1f, 0.9f, 0.7f, tank.recoil * 0.9f);
        }

        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            var b = bullets[i];
            b.rt.anchoredPosition += new Vector2(b.vx * dt, 0f);
            b.trail -= dt;
            if (b.trail <= 0f)
            {
                b.trail = 0.03f;
                var tr = Box(fxRoot, "Trail", b.rt.anchoredPosition + new Vector2(0, UnityEngine.Random.Range(-5f, 5f)), Vector2.one * 12f, b.color);
                tr.sprite = round; tr.type = Image.Type.Sliced;
                trails.Add(new Trail { rt = tr.rectTransform, img = tr, life = 0.5f });
            }
            if (Mathf.Abs(b.rt.anchoredPosition.x) > 1100f) { Destroy(b.rt.gameObject); bullets.RemoveAt(i); }
        }

        for (int i = trails.Count - 1; i >= 0; i--)
        {
            var tr = trails[i];
            tr.life -= dt;
            if (tr.life <= 0f) { Destroy(tr.rt.gameObject); trails.RemoveAt(i); continue; }
            float k = tr.life / 0.5f;
            var c = tr.img.color; c.a = 0.7f * k; tr.img.color = c;
            tr.rt.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, k);
        }
    }

    void Fire(TankArt tank)
    {
        tank.recoil = 1f;
        var color = Color.Lerp(tank.color, Color.white, 0.55f);
        var start = tank.root.anchoredPosition + new Vector2(tank.dir * 98f, 0f);
        var img = Box(fxRoot, "Bullet", start, new Vector2(38, 14), color);
        img.sprite = round; img.type = Image.Type.Sliced;
        bullets.Add(new Bullet { rt = img.rectTransform, vx = tank.dir * 950f, color = tank.color });
    }

    // ---------------------------------------------------------------- Procedural sprites

    /// A white square plate with chamfered (cut) corners, 9-sliced so it stretches to any size with the corners intact.
    /// Hard-edged on purpose: no anti-aliasing, so it stays crisp under the pixelating shader.
    static Sprite MakeChamfered(int size, int cut)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // distance in from the nearest corner, along each axis
                int dx = Mathf.Min(x, size - 1 - x), dy = Mathf.Min(y, size - 1 - y);
                bool clipped = dx < cut && dy < cut && dx + dy < cut - 1;
                tex.SetPixel(x, y, clipped ? new Color(1, 1, 1, 0) : Color.white);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(cut, cut, cut, cut));
    }

    /// Diagonal amber and black hazard stripes in a 24 px tile (tiled along the top and bottom bands).
    static Sprite hazard;
    static Sprite HazardSprite
    {
        get
        {
            if (hazard != null) return hazard;
            const int n = 24;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var dark = new Color(0.05f, 0.05f, 0.03f); var yellow = new Color(0.90f, 0.62f, 0.12f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) tex.SetPixel(x, y, ((x + y) / 6) % 2 == 0 ? yellow : dark);
            tex.Apply();
            hazard = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            return hazard;
        }
    }

    /// A thin white circle outline (radar rings).
    static Sprite MakeRing(int size, float thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(thickness * 0.5f + 0.5f - Mathf.Abs(d - (half - thickness)))));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// A radar sweep: a quarter-circle wedge that is brightest along its leading edge (pointing right) and fades behind it.
    static Sprite MakeSweep(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var d = new Vector2(x + 0.5f - half, y + 0.5f - half);
                float behind = Mathf.Repeat(Mathf.Atan2(d.y, d.x), Mathf.PI * 2f);   // angle behind the leading edge (the sweep turns clockwise)
                float a = d.magnitude <= half && behind < 1.2f ? Mathf.Pow(1f - behind / 1.2f, 2f) : 0f;
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// A soft round glow (white, fading to transparent at the edge).
    static Sprite MakeGlow(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static Sprite MakeGradient(Color top, Color bottom)
    {
        const int h = 64;
        var tex = new Texture2D(2, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < 2; x++) tex.SetPixel(x, y, Color.Lerp(bottom, top, y / (h - 1f)));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 100f);
    }

    // ---------------------------------------------------------------- Helpers

    static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    static RectTransform Rect(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static Image Box(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var r = Rect(parent, name, pos, size);
        var img = r.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// A soft glow image (needs `glow` built first). size 0 keeps the size to be set by the caller.
    RectTransform Glow(Transform parent, Vector2 pos, float size, Color color)
    {
        var img = Box(parent, "Glow", pos, Vector2.one * size, color);
        img.sprite = glow;
        return img.rectTransform;
    }

    /// Outline colour for text of this colour: the usual dark navy, or a pale tint when the text itself is dark, so the
    /// outline always differs clearly from the text.
    public static Color OutlineFor(Color text)
    {
        float lum = 0.3f * text.r + 0.59f * text.g + 0.11f * text.b;
        return lum > 0.35f ? new Color(0.02f, 0.03f, 0.08f, 0.9f) : new Color(0.92f, 0.95f, 1f, 0.9f);
    }

    /// Makes UI text easier to read without changing its style: translucent text becomes more opaque, and dark saturated
    /// colours (some player colours) get a little lighter. Used for every piece of UI text in the game.
    public static Color Contrast(Color c)
    {
        if (c.a > 0.05f && c.a < 1f) c.a = Mathf.Lerp(c.a, 1f, 0.55f);
        float max = Mathf.Max(c.r, c.g, c.b), min = Mathf.Min(c.r, c.g, c.b);
        if (max - min > 0.3f && 0.3f * c.r + 0.59f * c.g + 0.11f * c.b < 0.6f)
        {
            float a = c.a;
            c = Color.Lerp(c, Color.white, 0.25f);
            c.a = a;
        }
        return c;
    }


    /// Makes text survive the retro shader (it pixelates the screen to ~270 lines and adds cyan edge glow): light colours are
    /// pushed toward white, and every text gets a thick, fully opaque outline that contrasts with it (dark for light text, pale
    /// for dark text). Only text colours and outline colours are touched.
    static Material textMaterial;

    /// The UI/RetroText material: text drawn with it is left alone by the Retro full-screen pass (no posterizing or neon glow).
    /// Assets/Resources/RetroText.mat is made by Editor/RetroTextSetup.cs; null if neither it nor the shader can be found.
    public static Material RetroTextMaterial()
    {
        if (textMaterial != null) return textMaterial;
        textMaterial = Resources.Load<Material>("RetroText");
        if (textMaterial == null)
        {
            var sh = Shader.Find("UI/RetroText");
            if (sh != null) textMaterial = new Material(sh) { name = "RetroText (runtime)" };
        }
        return textMaterial;
    }

    public static void Readable(Text t)
    {
        var tm = RetroTextMaterial();
        if (tm != null) t.material = tm;
        var c = t.color;
        float lum = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
        if (lum > 0.5f) { float a = c.a; c = Color.Lerp(c, Color.white, 0.35f); c.a = a; t.color = c; }
        var o = OutlineFor(c); o.a = 1f;
        var ol = t.gameObject.GetComponent<Outline>();
        if (ol == null) ol = t.gameObject.AddComponent<Outline>();
        ol.effectColor = o;
        float d = Mathf.Max(3f, t.fontSize * 0.06f);
        ol.effectDistance = new Vector2(d, -d);
    }
    Text AddText(RectTransform r, string text, int size, FontStyle style, Color color)
    {
        var t = r.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = MainMenuUI.Contrast(color);
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        MainMenuUI.Readable(t);
        return t;
    }
}

/// A steel menu button: a dark plate in a coloured frame that inverts on hover (solid colour, dark text), with two small lamps
/// at its ends that light up, and hover/click sounds.
public class MenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    Image fill, lampL, lampR;
    CanvasGroup group;
    Text label;
    Color color, idle, labelColor;
    Action onClick;
    bool hover;
    float k;

    public void Init(Image fill, Text label, Image lampL, Image lampR, Color color, Color idle, Color labelColor, Action onClick)
    {
        this.fill = fill; this.label = label; this.lampL = lampL; this.lampR = lampR; this.color = color; this.idle = idle; this.labelColor = labelColor; this.onClick = onClick;
    }

    void OnDisable() { hover = false; k = 0f; }

    /// While the options window is open only its own buttons work; every other menu, lobby and game over button is dead.
    bool Blocked
    {
        get
        {
            if (!MainMenuUI.OptionsOpen) return false;
            var c = GetComponentInParent<Canvas>();
            return c == null || c.rootCanvas.name != "Options";
        }
    }

    void Update()
    {
        bool blocked = Blocked;
        if (blocked) hover = false;
        if (blocked || group != null)   // hide the whole button (frame, plate, label) while the options window is open
        {
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = blocked ? 0f : 1f;
        }
        k = Mathf.MoveTowards(k, hover ? 1f : 0f, Time.unscaledDeltaTime * 12f);
        float ease = k * k * (3f - 2f * k);
        fill.color = Color.Lerp(idle, new Color(0.43f, 0.46f, 0.39f, 1f), ease);   // same steel hover fill on every button (only the frame colour differs)
        label.color = Color.Lerp(labelColor, new Color(1f, 0.98f, 0.88f), ease);   // text brightens on hover
        lampL.color = lampR.color = new Color(1f, 0.98f, 0.88f, ease);   // light squares beside the text
    }

    public void OnPointerEnter(PointerEventData e) { if (Blocked) return; hover = true; Sfx.CardHover(); }
    public void OnPointerExit(PointerEventData e) => hover = false;
    public void OnPointerClick(PointerEventData e) { if (Blocked) return; Sfx.Back(); onClick?.Invoke(); }
}
