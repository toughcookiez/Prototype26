using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// The main menu, shown until a game is hosted or joined. Built in code: a night-blue gradient with drifting neon glows and a
/// faint grid, a big glowing title, rounded neon buttons, and two little tanks trading shots behind it all.
public partial class MainMenuUI : MonoBehaviour
{
    static readonly Color Cyan = new Color(0.25f, 0.9f, 1f);
    static readonly Color Magenta = new Color(1f, 0.35f, 0.9f);
    static readonly Color Orange = new Color(1f, 0.62f, 0.22f);
    static readonly Color Grey = new Color(0.62f, 0.68f, 0.8f);
    static readonly Color Glass = new Color(0.07f, 0.09f, 0.16f, 0.92f);

    class TankArt { public RectTransform root, body; public Image flash; public float dir, recoil; public Color color; }
    class Bullet { public RectTransform rt; public float vx, trail; public Color color; }
    class Trail { public RectTransform rt; public Image img; public float life; }

    NetworkUI net;
    GameObject root;
    bool built;
    Font font;
    Sprite round, glow, gradient, solidGradient;
    InputField address;

    RectTransform grid, fxRoot, titleRect;
    RectTransform glowA, glowB;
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
        UpdateScoreAndGameOver(nm);   // (in MainMenuUI.GameOver.cs)
        UpdateOptions(nm);            // (in MainMenuUI.Options.cs)
    }

    void InitAssets()
    {
        if (font != null) return;
        EnsureEventSystem();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        round = MakeRounded(64, 22);
        glow = MakeGlow(128);
        solidGradient = MakeGradient(new Color(0.03f, 0.05f, 0.12f), new Color(0.11f, 0.05f, 0.18f));   // opaque, for the lobby
        gradient = MakeGradient(new Color(0.03f, 0.05f, 0.12f, 0.82f), new Color(0.11f, 0.05f, 0.18f, 0.82f));   // translucent: the arena shows through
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

        // Background: gradient, two big soft glows that drift, and a faint scrolling grid
        var bg = Box(root.transform, "Background", Vector2.zero, Vector2.zero, Color.white);
        Stretch(bg.rectTransform);
        bg.sprite = gradient;
        glowA = Glow(root.transform, new Vector2(-600, 220), 1500, new Color(Cyan.r, Cyan.g, Cyan.b, 0.20f));
        glowB = Glow(root.transform, new Vector2(650, -200), 1600, new Color(Magenta.r, Magenta.g, Magenta.b, 0.17f));

        grid = Rect(root.transform, "Grid", Vector2.zero, Vector2.zero);
        var line = new Color(1, 1, 1, 0.045f);
        for (int x = -1200; x <= 1200; x += 80) Box(grid, "V", new Vector2(x, 0), new Vector2(2, 1500), line);
        for (int y = -720; y <= 720; y += 80) Box(grid, "H", new Vector2(0, y), new Vector2(2600, 2), line);

        // Two tanks trading shots behind the menu
        fxRoot = Rect(root.transform, "Fx", Vector2.zero, Vector2.zero);
        tanks.Add(MakeTank(new Vector2(-760, -400), 1f, TankController.ColorFor(0)));   // the two players' colours from the game
        tanks.Add(MakeTank(new Vector2(760, -400), -1f, TankController.ColorFor(1)));

        // Title
        Glow(root.transform, new Vector2(0, 260), 1300, new Color(Cyan.r, Cyan.g, Cyan.b, 0.16f)).sizeDelta = new Vector2(1300, 420);
        titleRect = Rect(root.transform, "Title", new Vector2(0, 260), new Vector2(1500, 220));
        var title = AddText(titleRect, $"<color=#{ColorUtility.ToHtmlStringRGB(Cyan)}>T.<size=28> </size>A.</color><color=#{ColorUtility.ToHtmlStringRGB(Magenta)}>N.K</color>",
            170, FontStyle.Bold, Color.white);
        title.material = null;   // the game title keeps the normal look (all other text uses the RetroText shader)
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.55f); shadow.effectDistance = new Vector2(0, -10);
        var outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = OutlineFor(title.color); outline.effectDistance = new Vector2(4, -4);

        // (text is large on purpose: the retro shader renders at 270 lines, so small text would turn to mush)
        var sub = Rect(root.transform, "Tagline", new Vector2(0, 140), new Vector2(1200, 60));
        AddText(sub, "TINY ARMORED NOISY KARTS", 44, FontStyle.Bold, new Color(1f, 0.82f, 0.3f));
        Box(root.transform, "Divider", new Vector2(0, 92), new Vector2(200, 8), new Color(Magenta.r, Magenta.g, Magenta.b, 0.8f)).sprite = round;

        // Buttons and the address box
        MakeButton("HOST GAME", new Vector2(0, 20), Cyan, () => net?.Host());
        BuildAddressField(new Vector2(0, -80));
        MakeButton("JOIN GAME", new Vector2(0, -180), Magenta, TryJoin);
        MakeButton("QUIT", new Vector2(0, -280), Grey, Quit);

        var hint = Rect(root.transform, "Hint", new Vector2(0, -495), new Vector2(1700, 50));
        AddText(hint, "WASD move   MOUSE aim   CLICK shoot   SHIFT dash", 40, FontStyle.Bold, new Color(1, 1, 1, 0.45f));
        var ver = Rect(root.transform, "Version", new Vector2(820, -500), new Vector2(240, 44));
        AddText(ver, "v0.1", 36, FontStyle.Bold, new Color(1, 1, 1, 0.35f)).alignment = TextAnchor.MiddleRight;
    }

    void MakeButton(string label, Vector2 pos, Color color, Action onClick, Transform parent = null)
    {
        parent = parent != null ? parent : root.transform;
        var glowImg = Glow(parent, pos, 0, new Color(color.r, color.g, color.b, 0f));
        glowImg.sizeDelta = new Vector2(720, 240);

        var border = Box(parent, label, pos, new Vector2(520, 96), color);
        border.sprite = round; border.type = Image.Type.Sliced; border.raycastTarget = true;
        var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(508, 84), Glass);
        fill.sprite = round; fill.type = Image.Type.Sliced;
        var textRect = Rect(fill.transform, "Label", Vector2.zero, new Vector2(508, 84));
        var text = AddText(textRect, label, 60, FontStyle.Bold, color);

        border.gameObject.AddComponent<MenuButton>().Init(fill, text, glowImg.GetComponent<Image>(), color, Glass, onClick);
    }

    void BuildAddressField(Vector2 pos)
    {
        addressGlow = Glow(root.transform, pos, 0, new Color(Cyan.r, Cyan.g, Cyan.b, 0f)).GetComponent<Image>();
        addressGlow.rectTransform.sizeDelta = new Vector2(720, 220);
        var border = Box(root.transform, "Address", pos, new Vector2(520, 80), new Color(1, 1, 1, 0.25f));
        border.sprite = round; border.type = Image.Type.Sliced; border.raycastTarget = true;
        addressBorder = border;
        var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(512, 72), new Color(0.04f, 0.05f, 0.1f, 0.95f));
        fill.sprite = round; fill.type = Image.Type.Sliced;
        addressFill = fill;

        var textRect = Rect(fill.transform, "Text", Vector2.zero, new Vector2(480, 72));
        var text = AddText(textRect, "", 48, FontStyle.Bold, Color.white);
        text.supportRichText = false;
        var phRect = Rect(fill.transform, "Placeholder", Vector2.zero, new Vector2(480, 72));
        var placeholder = AddText(phRect, "LOBBY CODE", 44, FontStyle.Bold, new Color(1, 1, 1, 0.3f));
        addressPlaceholder = placeholder;

        address = border.gameObject.AddComponent<InputField>();
        address.transition = Selectable.Transition.None;
        address.targetGraphic = border;
        address.textComponent = text;
        address.placeholder = placeholder;
        address.lineType = InputField.LineType.SingleLine;
        address.characterLimit = 21;
        address.caretColor = Color.white;
        address.caretWidth = 5;            // thick enough to survive the pixelating shader
        address.customCaretColor = true;
        address.onValidateInput = (s, i, c) => char.ToUpperInvariant(c);   // codes are upper case
        address.onSubmit.AddListener(s => TryJoin());
    }

    Text addressPlaceholder;
    Image addressBorder, addressFill, addressGlow;
    float invalidTimer, focusK;

    /// Join with the lobby code (or address) in the box; flashes "INVALID CODE" if it isn't one.
    void TryJoin()
    {
        if (SteamBackend.Ready && SteamBackend.LooksLikeCode(address.text)) { net?.JoinSteam(address.text, () => { address.text = ""; invalidTimer = 1.5f; }); return; }
        if (LobbyCode.TryResolve(address.text, out string target)) { net?.Join(target); return; }
        address.text = "";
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
    RectTransform lobbyGlowA, lobbyGlowB, spinner, startHolder, cancelHolder;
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
                var img = Box(parent, "Block", pos, Vector2.one * (BlockSize + 4f), Color.Lerp(new Color(0.04f, 0.06f, 0.14f), new Color(0.13f, 0.05f, 0.2f), d));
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

        lobbyGlowA.anchoredPosition = new Vector2(-600 + Mathf.Sin(t * 0.25f) * 140f, 220 + Mathf.Cos(t * 0.2f) * 80f);
        lobbyGlowB.anchoredPosition = new Vector2(650 + Mathf.Cos(t * 0.22f) * 140f, -200 + Mathf.Sin(t * 0.27f) * 90f);

        int dots = (int)(t * 2.5f) % 4;
        string Dots() => new string('.', dots) + $"<color=#00000000>{new string('.', 3 - dots)}</color>";

        // 3-2-1 in the middle (replaces "VS"), then "GO!" while the screen fades out
        int count = mm != null ? mm.Countdown.Value : 0;
        bool busy = count > 0 || inGame;
        if (count != lastCount) { lastCount = count; countTimer = 0f; if (count > 0) Sfx.CardSelect(); }
        countTimer += dt;
        if (busy)
        {
            float k = Mathf.Clamp01(countTimer / 0.35f);
            float pulse = Mathf.Lerp(1.7f, 1f, 1f - (1f - k) * (1f - k));
            vsText.text = inGame ? "GO!" : count.ToString();
            vsText.fontSize = 220;
            vsText.color = inGame ? new Color(0.4f, 1f, 0.5f) : Cyan;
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
            if (opp) Sfx.CardSelect();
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
            subText.text = lobbyHasCode ? "TELL A FRIEND TO JOIN WITH THIS CODE" : "TELL A FRIEND TO JOIN WITH THIS ADDRESS";
            p2Status.text = "WAITING..."; p2Status.color = Contrast(new Color(1, 1, 1, 0.45f));
            p2Border.color = new Color(1, 1, 1, 0.25f);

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
        var p2Color = TankController.ColorFor(host ? 1UL : nm.LocalClientId);
        var grey = new Color(1, 1, 1, 0.25f);

        lobbyRoot = NewCanvas("Lobby", 450);
        lobbyGroup = lobbyRoot.AddComponent<CanvasGroup>();
        var parent = lobbyRoot.transform;

        // Same backdrop as the menu
        var bg = Box(parent, "Background", Vector2.zero, Vector2.zero, Color.white);
        Stretch(bg.rectTransform);
        bg.sprite = solidGradient;   // fully opaque: the level behind must not show through
        bg.raycastTarget = true;     // clicks don't reach anything behind the lobby
        lobbyGlowA = Glow(parent, new Vector2(-600, 220), 1500, new Color(Cyan.r, Cyan.g, Cyan.b, 0.20f));
        lobbyGlowB = Glow(parent, new Vector2(650, -200), 1600, new Color(Magenta.r, Magenta.g, Magenta.b, 0.17f));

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
            var pill = Box(parent, "Code Pill", new Vector2(0, 210), new Vector2(760, 96), Cyan);
            pill.sprite = round; pill.type = Image.Type.Sliced;
            var pillFill = Box(pill.transform, "Fill", Vector2.zero, new Vector2(748, 84), Glass);
            pillFill.sprite = round; pillFill.type = Image.Type.Sliced;
            var codeText = AddText(Rect(pillFill.transform, "Text", Vector2.zero, new Vector2(740, 84)), shown, lobbyHasCode ? 84 : 64, FontStyle.Bold, Cyan);
            if (lobbyHasCode) codeText.text = string.Join(" ", shown.ToCharArray());   // spaced out so it is easy to read out loud
            AddText(Rect(parent, "Address", new Vector2(0, 130), new Vector2(1400, 50)),
                steamCode ? "ONLINE VIA STEAM  -  OR FRIENDS CAN USE JOIN GAME IN STEAM" : lobbyHasCode ? $"OR JOIN BY ADDRESS  {ip}" : "", 36, FontStyle.Bold, new Color(1, 1, 1, 0.4f));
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
            MakeButton("START GAME", Vector2.zero, Cyan, () => MatchManager.Instance?.ServerStartGame(), startHolder);
            startHolder.gameObject.SetActive(false);
        }
        cancelHolder = Rect(parent, "Cancel Holder", new Vector2(0, -450), Vector2.zero);
        MakeButton(host ? "CANCEL" : "LEAVE", Vector2.zero, Grey, () => NetworkManager.Singleton?.Shutdown(), cancelHolder);
    }

    RectTransform BuildCard(Transform parent, Vector2 pos, string title, Color color, bool filled, out Image border, out Text status)
    {
        border = Box(parent, title, pos, new Vector2(460, 400), color);
        border.sprite = round; border.type = Image.Type.Sliced;
        var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(448, 388), Glass);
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

        // The code box lights up while you are typing in it
        focusK = Mathf.MoveTowards(focusK, address.isFocused ? 1f : 0f, dt * 8f);
        addressBorder.color = Color.Lerp(new Color(1, 1, 1, 0.25f), Cyan, focusK);
        addressFill.color = Color.Lerp(new Color(0.04f, 0.05f, 0.1f, 0.95f), new Color(0.06f, 0.14f, 0.2f, 0.98f), focusK);
        addressGlow.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f * focusK);
        addressBorder.rectTransform.localScale = Vector3.one * (1f + 0.03f * focusK);

        invalidTimer = Mathf.Max(0f, invalidTimer - dt);
        addressPlaceholder.text = invalidTimer > 0f ? "INVALID CODE" : "LOBBY CODE";
        // The hint disappears as soon as you click into the box (except the red "invalid" flash)
        addressPlaceholder.color = invalidTimer > 0f ? new Color(1f, 0.35f, 0.35f, 0.9f)
            : address.isFocused ? new Color(1, 1, 1, 0f) : new Color(1, 1, 1, 0.3f);

        grid.anchoredPosition = new Vector2(Mathf.Repeat(t * 14f, 80f), Mathf.Repeat(-t * 10f, 80f));
        glowA.anchoredPosition = new Vector2(-600 + Mathf.Sin(t * 0.25f) * 140f, 220 + Mathf.Cos(t * 0.2f) * 80f);
        glowB.anchoredPosition = new Vector2(650 + Mathf.Cos(t * 0.22f) * 140f, -200 + Mathf.Sin(t * 0.27f) * 90f);

        titleRect.anchoredPosition = new Vector2(0, 260 + Mathf.Sin(t * 1.6f) * 7f);
        titleRect.localScale = Vector3.one * (1f + Mathf.Sin(t * 1.6f + 1f) * 0.012f);

        // The tanks take turns shooting
        fireTimer -= dt;
        if (fireTimer <= 0f)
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

    /// A white rounded square, 9-sliced so it stretches to any size with the corners intact.
    static Sprite MakeRounded(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, size - radius), cy = Mathf.Clamp(py, radius, size - radius);
                float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(radius - d + 0.5f)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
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

/// A neon menu button: glass fill that lights up on hover, with a glow behind it and hover/click sounds.
public class MenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    Image fill, glow;
    Text label;
    Color color, idle;
    Action onClick;
    bool hover;
    float k;

    public void Init(Image fill, Text label, Image glow, Color color, Color idle, Action onClick)
    {
        this.fill = fill; this.label = label; this.glow = glow; this.color = color; this.idle = idle; this.onClick = onClick;
    }

    void OnDisable() { hover = false; k = 0f; }

    void Update()
    {
        k = Mathf.MoveTowards(k, hover ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        float ease = k * k * (3f - 2f * k);
        transform.localScale = Vector3.one * (1f + 0.04f * ease);
        fill.color = Color.Lerp(idle, new Color(color.r * 0.35f, color.g * 0.35f, color.b * 0.35f, 0.95f), ease);
        label.color = Color.Lerp(color, Color.white, ease);
        glow.color = new Color(color.r, color.g, color.b, 0.4f * ease);
    }

    public void OnPointerEnter(PointerEventData e) { hover = true; Sfx.CardHover(); }
    public void OnPointerExit(PointerEventData e) => hover = false;
    public void OnPointerClick(PointerEventData e) { Sfx.CardSelect(); onClick?.Invoke(); }
}
