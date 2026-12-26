using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// The between-rounds scoreboard, and the game over screen when someone reaches MatchManager.WinScore.
/// (Part of MainMenuUI so it can share its look and drawing helpers.)
public partial class MainMenuUI
{
    /// True while the game over screen is on screen.
    public static bool GameOverOpen { get; private set; }
    /// True while the between-rounds scoreboard is on screen.
    public static bool ScoreboardOpen { get; private set; }
    /// True from the moment the match is decided, so nobody can keep driving and shooting while the screen is about to appear.
    static bool matchDecided;
    /// Any full-screen UI that should freeze the tanks.
    public static bool ScreenOpen => LobbyOpen || GameOverOpen || ScoreboardOpen || matchDecided || OptionsOpen;

    const float GameOverDelay = 1.8f;   // let the final kill play out before the screen appears

    // ---- Scoreboard
    GameObject sbRoot;
    CanvasGroup sbGroup;
    readonly Image[][] sbPips = new Image[2][];
    readonly Text[] sbScores = new Text[2];
    Text sbPlus;
    int sbWinSlot = -1;
    float sbAge;
    bool sbPointGiven;

    // ---- Game over screen
    GameObject overRoot;
    CanvasGroup overGroup;
    Text waitingOver;
    TankArt winnerTank;
    float overSeenAt = -1f, overAge;
    RectTransform[] confetti;
    Vector2[] confettiVel;
    float[] confettiPhase;
    Color winnerColor;
    CanvasGroup revealGroup;
    Text suspense;
    Image flashImg;
    float revealAt;
    bool didReveal;

    /// True while the game over drum roll / victory sound play: the music dips so they stand out.
    public static bool QuietMusic { get; private set; }

    void UpdateScoreAndGameOver(NetworkManager nm)
    {
        var mm = MatchManager.Instance;
        bool connected = nm != null && (nm.IsServer || nm.IsClient);
        bool playing = connected && mm != null && mm.GameStarted.Value && !LobbyOpen;
        bool over = playing && mm.GameOverWinner.Value >= 0;
        matchDecided = over;

        if (over) { if (overSeenAt < 0f) overSeenAt = Time.unscaledTime; }
        else overSeenAt = -1f;
        bool showOver = over && Time.unscaledTime - overSeenAt >= GameOverDelay;

        // The game over screen is built fresh each time it opens, for this player's role
        if (showOver && !GameOverOpen) BuildGameOver(nm, mm);
        if (!showOver && overRoot != null) { Destroy(overRoot); overRoot = null; }
        if (!showOver) QuietMusic = false;
        GameOverOpen = showOver;
        if (showOver) { AnimateGameOver(nm); InMenuFlow = true; }   // menu music for the winner's moment

        // Scoreboard between rounds
        bool showBoard = playing && !over && mm.ScoreboardUp.Value;
        if (showBoard && !ScoreboardOpen) BuildScoreboard(nm, mm);
        if (!showBoard && sbRoot != null) { Destroy(sbRoot); sbRoot = null; }
        ScoreboardOpen = showBoard;
        if (showBoard) AnimateScoreboard(mm);

        // Round result sound: the winner hears the win sting and the loser the lose sting, the moment the result arrives
        // (not tied to the banner, which the card picker can hide)
        int roundWinner = mm != null ? mm.Winner.Value : -1;
        if (roundWinner != lastRoundWinner)
        {
            lastRoundWinner = roundWinner;
            if (playing && !over && roundWinner >= 0)
            {
                if ((ulong)roundWinner == nm.LocalClientId) Sfx.RoundWin(); else Sfx.RoundLose();
            }
        }

        // Round result banner: from the moment a round ends until the scoreboard takes over
        bool hasOffer = mm != null && mm.CurrentOffer != null && mm.CurrentOffer.Length > 0;   // the card picker owns the screen
        bool showBanner = playing && !over && !showBoard && !hasOffer && mm.Winner.Value != -1;
        if (showBanner && bannerRoot == null) BuildBanner(mm);
        if (!showBanner && bannerRoot != null) { Destroy(bannerRoot); bannerRoot = null; }
        if (showBanner && bannerRoot != null) AnimateBanner(mm);
    }

    // ---------------------------------------------------------------- Round result banner

    int lastRoundWinner = -1;
    GameObject bannerRoot;
    RectTransform bannerBand, bannerTitle;
    Text bannerSub;
    float bannerAge;

    void BuildBanner(MatchManager mm)
    {
        InitAssets();
        bannerAge = 0f;
        bool draw = mm.Winner.Value < 0;
        var color = draw ? Color.white : TankController.ColorFor((ulong)mm.Winner.Value);
        string text = draw ? "DRAW!" : $"{TankUpgrades.LabelOfSlot(MatchManager.SlotOf((ulong)mm.Winner.Value))} WINS!";

        bannerRoot = NewCanvas("Round Banner", 50);   // below the card picker (100)
        var parent = bannerRoot.transform;

        // A dark band across the screen with a bright line top and bottom in the winner's colour
        bannerBand = Rect(parent, "Band", new Vector2(0, 40), Vector2.zero);
        Box(bannerBand, "Back", Vector2.zero, new Vector2(2600, 250), new Color(0.03f, 0.04f, 0.09f, 1f));   // opaque: nothing from the game may show through
        Box(bannerBand, "Top", new Vector2(0, 125), new Vector2(2600, 8), color);
        Box(bannerBand, "Bottom", new Vector2(0, -125), new Vector2(2600, 8), color);

        bannerTitle = Rect(parent, "Title", new Vector2(0, 60), new Vector2(1700, 170));
        var title = AddText(bannerTitle, text, Mathf.RoundToInt(WinnerFontSize(text.Replace(" WINS!", "")) * 150f / 140f), FontStyle.Bold, color);
        title.material = null;   // the "X WINS!" banner keeps the normal retro look
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.7f); shadow.effectDistance = new Vector2(0, -10);
        var outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = OutlineFor(title.color); outline.effectDistance = new Vector2(5, -5);

        bannerSub = AddText(Rect(parent, "Sub", new Vector2(0, -50), new Vector2(1500, 70)), "", 50, FontStyle.Bold, new Color(1, 1, 1, 0.75f));
    }

    void AnimateBanner(MatchManager mm)
    {
        bannerAge += Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        // The band sweeps open, then the text slams in (big, shrinking to size with a little overshoot)
        float open = Ease(bannerAge / 0.25f);
        bannerBand.localScale = new Vector3(1f, open, 1f);
        float slam = Mathf.Clamp01((bannerAge - 0.05f) / 0.3f);
        float scale = Mathf.Lerp(1.8f, 1f, 1f - (1f - slam) * (1f - slam)) + Mathf.Sin(slam * Mathf.PI) * 0.08f;
        bannerTitle.localScale = Vector3.one * (slam > 0f ? scale : 0f);

        if (mm.Picking.Value)
        {
            int dots = (int)(t * 2.5f) % 4;
            bannerSub.text = "CHOOSING AN UPGRADE" + new string('.', dots) + $"<color=#00000000>{new string('.', 3 - dots)}</color>";
        }
        else bannerSub.text = "";
    }

    static Color SlotColor(NetworkManager nm, int slot)
    {
        if (slot == 0) return TankController.ColorFor(NetworkManager.ServerClientId);
        if (!nm.IsServer) return TankController.ColorFor(nm.LocalClientId);
        foreach (var id in nm.ConnectedClientsIds)
            if (id != NetworkManager.ServerClientId) return TankController.ColorFor(id);
        return TankController.ColorFor(1);
    }

    /// A player colour made lighter so text in it stands out on the dark panels (same hue).
    static Color Readable(Color c) => Color.Lerp(c, Color.white, 0.4f);

    // ---------------------------------------------------------------- Scoreboard (between rounds)

    void BuildScoreboard(NetworkManager nm, MatchManager mm)
    {
        InitAssets();
        sbAge = 0f;
        sbPointGiven = false;
        int mySlot = nm.IsServer ? 0 : 1;
        sbWinSlot = mm.Winner.Value >= 0 ? MatchManager.SlotOf((ulong)mm.Winner.Value) : -1;   // -1 = a draw

        sbRoot = NewCanvas("Scoreboard", 440);
        sbGroup = sbRoot.AddComponent<CanvasGroup>();
        sbGroup.alpha = 0f;
        var parent = sbRoot.transform;

        var bg = Box(parent, "Background", Vector2.zero, Vector2.zero, Color.white);
        Stretch(bg.rectTransform);
        bg.sprite = solidGradient;   // fully opaque: the level must not show through
        bg.raycastTarget = true;
        sbBackdrop = Backdrop(parent, Khaki);

        AddText(Rect(parent, "Title", new Vector2(0, 340), new Vector2(1600, 110)), "SCOREBOARD", 90, FontStyle.Bold, Color.white);
        string result = sbWinSlot < 0 ? "DRAW" : $"{TankUpgrades.LabelOfSlot(sbWinSlot)} WON THE ROUND";
        AddText(Rect(parent, "Result", new Vector2(0, 250), new Vector2(1600, 70)), result, 50, FontStyle.Bold,
            sbWinSlot < 0 ? new Color(1, 1, 1, 0.9f) : Readable(SlotColor(nm, sbWinSlot)));

        for (int slot = 0; slot < 2; slot++)
        {
            float y = slot == 0 ? 90f : -90f;
            var color = SlotColor(nm, slot);

            var border = Box(parent, "Row " + (slot + 1), new Vector2(0, y), new Vector2(1160, 150), color);
            border.sprite = round; border.type = Image.Type.Sliced;
            var fill = Box(border.transform, "Fill", Vector2.zero, new Vector2(1148, 138), Plate);
            fill.sprite = round; fill.type = Image.Type.Sliced;

            var chip = Box(parent, "Chip", new Vector2(-490, y), Vector2.one * 72f, color);
            chip.sprite = round; chip.type = Image.Type.Sliced;

            var name = AddText(Rect(parent, "Name", new Vector2(-230, y), new Vector2(420, 100)),
                TankUpgrades.LabelOfSlot(slot), 52, FontStyle.Bold, Readable(color));
            name.alignment = TextAnchor.MiddleLeft;

            // One pip per point needed to win
            sbPips[slot] = new Image[MatchManager.WinScore];
            for (int i = 0; i < MatchManager.WinScore; i++)
            {
                var pip = Box(parent, "Pip", new Vector2(80 + i * 64, y), Vector2.one * 44f, color);
                pip.sprite = round; pip.type = Image.Type.Sliced;
                sbPips[slot][i] = pip;
            }

            sbScores[slot] = AddText(Rect(parent, "Score", new Vector2(470, y), new Vector2(160, 130)), "0", 120, FontStyle.Bold, Color.white);
        }

        sbPlus = AddText(Rect(parent, "Plus One", Vector2.zero, new Vector2(200, 80)), "+1", 70, FontStyle.Bold, new Color(1f, 0.85f, 0.3f, 0f));

        AddText(Rect(parent, "Goal", new Vector2(0, -260), new Vector2(1600, 60)), $"FIRST TO {MatchManager.WinScore} WINS THE MATCH", 44, FontStyle.Bold, new Color(1, 1, 1, 0.85f));
        AddText(Rect(parent, "Next", new Vector2(0, -350), new Vector2(1600, 60)), "NEXT ROUND STARTING SOON", 40, FontStyle.Bold, new Color(1, 1, 1, 0.65f));
    }

    void AnimateScoreboard(MatchManager mm)
    {
        if (sbRoot == null) return;
        sbAge += Time.unscaledDeltaTime;
        const float PointAt = 0.6f;

        // Fade in, and out again in the last moments (the server starts the next round when the time is up)
        sbGroup.alpha = Mathf.Clamp01(sbAge / 0.3f) * (1f - Mathf.Clamp01((sbAge - (MatchManager.ScoreboardTime - 0.4f)) / 0.4f));
        AnimateBackdrop(sbBackdrop);

        for (int slot = 0; slot < 2; slot++)
        {
            int score = mm.ScoreOf(slot);
            // The round winner's point is added a moment after the screen opens, so you see it land
            int shown = (slot == sbWinSlot && sbAge < PointAt) ? score - 1 : score;
            sbScores[slot].text = shown.ToString();
            for (int i = 0; i < sbPips[slot].Length; i++)
            {
                var pip = sbPips[slot][i];
                bool filled = i < shown;
                var c = SlotColor(NetworkManager.Singleton, slot);
                pip.color = filled ? c : new Color(1, 1, 1, 0.14f);

                // The new pip grows in
                bool newest = slot == sbWinSlot && i == score - 1;
                float k = newest ? Mathf.Clamp01((sbAge - PointAt) / 0.35f) : 1f;
                pip.rectTransform.localScale = Vector3.one * (newest ? (1f + Mathf.Sin(k * Mathf.PI) * 0.8f) : 1f);
            }
            sbScores[slot].rectTransform.localScale = Vector3.one * (slot == sbWinSlot && sbAge >= PointAt ? 1f + Mathf.Max(0f, 0.5f - (sbAge - PointAt) * 1.2f) : 1f);
        }

        if (sbWinSlot >= 0)
        {
            if (!sbPointGiven && sbAge >= PointAt) { sbPointGiven = true; Sfx.Back(); }
            // "+1" floats up from the winner's score
            float f = Mathf.Clamp01((sbAge - PointAt) / 0.9f);
            float y = (sbWinSlot == 0 ? 90f : -90f) + 20f + f * 70f;
            sbPlus.rectTransform.anchoredPosition = new Vector2(470, y + 55f);
            sbPlus.color = new Color(1f, 0.85f, 0.3f, sbAge >= PointAt ? 1f - f : 0f);
        }
    }

    // ---------------------------------------------------------------- Game over screen

    /// Big "NAME WINS!" text: shrinks for long names so it still fits on one line.
    static int WinnerFontSize(string text) => Mathf.Clamp(Mathf.RoundToInt(140f * 11f / Mathf.Max(11, text.Length + 6)), 70, 140);

    void BuildGameOver(NetworkManager nm, MatchManager mm)
    {
        InitAssets();
        int winSlot = mm.GameOverWinner.Value;
        int mySlot = nm.IsServer ? 0 : 1;
        bool iWon = winSlot == mySlot;
        winnerColor = SlotColor(nm, winSlot);
        string winLabel = TankUpgrades.LabelOfSlot(winSlot);
        overAge = 0f;
        didReveal = false;
        revealAt = Mathf.Clamp(Sfx.DrumRoll(), 1.2f, 3.5f);   // the drum roll sets how long the suspense lasts

        overRoot = NewCanvas("Game Over", 460);
        overGroup = overRoot.AddComponent<CanvasGroup>();
        overGroup.alpha = 0f;
        var parent = overRoot.transform;

        var bg = Box(parent, "Background", Vector2.zero, Vector2.zero, Color.white);
        Stretch(bg.rectTransform);
        bg.sprite = solidGradient;   // fully opaque: the level must not show through
        bg.raycastTarget = true;
        overBackdrop = Backdrop(parent, winnerColor);
        foreach (var r in overBackdrop) r.gameObject.SetActive(false);   // plain background on this screen: no grid, no glows

        // Before the reveal: just the heading and a drum roll. Everything about the winner lives in `reveal`.
        AddText(Rect(parent, "Game Over", new Vector2(0, 440), new Vector2(1600, 100)), "GAME OVER", 80, FontStyle.Bold, new Color(1, 1, 1, 0.7f));
        suspense = AddText(Rect(parent, "Suspense", new Vector2(0, 40), new Vector2(1700, 140)), "AND THE WINNER IS...", 100, FontStyle.Bold, Color.white);
        var reveal = Rect(parent, "Reveal", Vector2.zero, Vector2.zero);
        revealGroup = reveal.gameObject.AddComponent<CanvasGroup>();
        revealGroup.alpha = 0f; revealGroup.interactable = false; revealGroup.blocksRaycasts = false;
        parent = reveal;

        Glow(parent, new Vector2(0, 120), 1500, new Color(winnerColor.r, winnerColor.g, winnerColor.b, 0.30f));

        // Confetti raining down behind everything else
        const int count = 70;
        confetti = new RectTransform[count];
        confettiVel = new Vector2[count];
        confettiPhase = new float[count];
        var palette = new[] { winnerColor, Color.white, new Color(1f, 0.85f, 0.3f), Khaki, Amber };
        for (int i = 0; i < count; i++)
        {
            float size = Random.Range(14f, 26f);
            var img = Box(parent, "Confetti", new Vector2(Random.Range(-1100f, 1100f), Random.Range(-600f, 600f)), new Vector2(size, size * Random.Range(0.5f, 1f)), palette[i % palette.Length]);
            confetti[i] = img.rectTransform;
            confettiVel[i] = new Vector2(Random.Range(-30f, 30f), Random.Range(150f, 320f));
            confettiPhase[i] = Random.Range(0f, 6.28f);
        }

        // The winner's tank, big
        winnerTank = MakeTank(new Vector2(0, 230), 1f, winnerColor, parent);
        winnerTank.root.localScale = Vector3.zero;

        var title = AddText(Rect(parent, "Winner", new Vector2(0, 20), new Vector2(1700, 160)), winLabel + " WINS!", WinnerFontSize(winLabel), FontStyle.Bold, winnerColor);
        title.material = null;   // keeps the normal retro look
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.6f); shadow.effectDistance = new Vector2(0, -8);
        AddText(Rect(parent, "Result", new Vector2(0, -80), new Vector2(1500, 70)), iWon ? "VICTORY!" : "BETTER LUCK NEXT TIME", 56, FontStyle.Bold,
            iWon ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 1f, 1f, 0.6f));

        // Final score
        var s0 = AddText(Rect(parent, "Score 1", new Vector2(-110, -200), new Vector2(180, 130)), mm.Score0.Value.ToString(), 120, FontStyle.Bold, SlotColor(nm, 0));
        var s1 = AddText(Rect(parent, "Score 2", new Vector2(110, -200), new Vector2(180, 130)), mm.Score1.Value.ToString(), 120, FontStyle.Bold, SlotColor(nm, 1));
        AddText(Rect(parent, "Dash", new Vector2(0, -200), new Vector2(100, 130)), "-", 110, FontStyle.Bold, new Color(1, 1, 1, 0.5f));
        s0.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);
        s1.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);

        // Buttons: the host picks what happens next
        if (nm.IsServer)
        {
            MakeButton("PLAY AGAIN", new Vector2(-290, -420), Khaki, () => MatchManager.Instance?.ServerRematch(), parent);
            MakeButton("MAIN MENU", new Vector2(290, -420), Steel, () => NetworkManager.Singleton?.Shutdown(), parent);
        }
        else
        {
            waitingOver = AddText(Rect(parent, "Waiting", new Vector2(0, -340), new Vector2(1400, 60)), "WAITING FOR HOST", 46, FontStyle.Bold, new Color(1, 1, 1, 0.6f));
            MakeButton("LEAVE", new Vector2(0, -440), Steel, () => NetworkManager.Singleton?.Shutdown(), parent);
        }

        // White flash over everything at the moment of the reveal
        flashImg = Box(overRoot.transform, "Flash", Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0));
        Stretch(flashImg.rectTransform);
    }

    void AnimateGameOver(NetworkManager nm)
    {
        if (overRoot == null) return;
        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        overAge += dt;
        overGroup.alpha = Mathf.Clamp01(overAge / 0.4f);
        AnimateBackdrop(overBackdrop);

        QuietMusic = overAge < revealAt + 4f;   // keep the music low under the drum roll and the victory sound

        if (!didReveal)
        {
            // Drum roll: the suspense text trembles harder as the roll builds
            float tension = Mathf.Clamp01(overAge / revealAt);
            suspense.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t * 28f) * 0.015f * (1f + tension * 3f));
            suspense.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t * 47f) * 6f * tension, 40f);

            if (overAge < revealAt) return;

            // The reveal: victory sound, white flash, shake, and the winner appears
            didReveal = true;
            Sfx.Victory();
            CameraShake.Shake(0.15f, 0.3f);
            flashImg.color = new Color(1, 1, 1, 0.8f);
            suspense.gameObject.SetActive(false);
            revealGroup.alpha = 1f; revealGroup.interactable = true; revealGroup.blocksRaycasts = true;
        }
        flashImg.color = new Color(1, 1, 1, Mathf.MoveTowards(flashImg.color.a, 0f, dt * 3f));

        // The tank pops in with a bounce, then rocks gently
        float pop = Mathf.Clamp01((overAge - revealAt) / 0.5f);
        float overshoot = 1f + Mathf.Sin(pop * Mathf.PI) * 0.3f;
        winnerTank.root.localScale = Vector3.one * (1.8f * pop * overshoot);
        winnerTank.root.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 2f) * 6f);
        winnerTank.root.anchoredPosition = new Vector2(0, 230 + Mathf.Sin(t * 3f) * 8f);

        for (int i = 0; i < confetti.Length; i++)
        {
            var p = confetti[i].anchoredPosition;
            p.y -= confettiVel[i].y * dt;
            p.x += (confettiVel[i].x + Mathf.Sin(t * 2f + confettiPhase[i]) * 40f) * dt;
            if (p.y < -620f) { p.y = 620f; p.x = Random.Range(-1100f, 1100f); }
            confetti[i].anchoredPosition = p;
            confetti[i].localEulerAngles = new Vector3(0, 0, t * 120f * (i % 2 == 0 ? 1f : -1f) + confettiPhase[i] * 50f);
        }

        if (waitingOver != null)
        {
            int dots = (int)(t * 2.5f) % 4;
            waitingOver.text = "WAITING FOR HOST" + new string('.', dots) + $"<color=#00000000>{new string('.', 3 - dots)}</color>";
        }
    }
}

// Animated backdrop shared by the scoreboard and game over screens (same look as the main menu and lobby)
public partial class MainMenuUI
{
    RectTransform[] sbBackdrop, overBackdrop;

    static Sprite ringSprite, sweepSprite;

    /// The tactical-map backdrop: a square grid (every fourth line heavier, like map sheets), radar rings and a slow radar sweep,
    /// and a faint scan bar. Returns {radar sweep, scan bar, container of it all}; AnimateBackdrop moves the first two.
    RectTransform[] Backdrop(Transform parent, Color accent)
    {
        if (ringSprite == null) ringSprite = MakeRing(256, 3f);
        if (sweepSprite == null) sweepSprite = MakeSweep(256);

        var all = Rect(parent, "Backdrop", Vector2.zero, Vector2.zero);
        var grid = Rect(all, "Grid", Vector2.zero, Vector2.zero);
        var minor = new Color(Khaki.r, Khaki.g, Khaki.b, 0.05f);
        var major = new Color(Khaki.r, Khaki.g, Khaki.b, 0.11f);
        for (int i = -8; i <= 8; i++)
        {
            var c = i % 4 == 0 ? major : minor;
            float w = i % 4 == 0 ? 4f : 2f;
            Box(grid, "V", new Vector2(i * 120f, 0), new Vector2(w, 1200), c);
            if (Mathf.Abs(i) <= 4) Box(grid, "H", new Vector2(0, i * 120f), new Vector2(2200, w), c);
        }

        // Radar rings and a crosshair, centred on the screen
        var ringColor = new Color(accent.r, accent.g, accent.b, 0.16f);
        foreach (var d in new[] { 480f, 840f, 1200f })
        {
            var ring = Box(all, "Ring", Vector2.zero, Vector2.one * d, ringColor);
            ring.sprite = ringSprite;
        }
        var sweep = Box(all, "Sweep", Vector2.zero, Vector2.one * 1200f, new Color(accent.r, accent.g, accent.b, 0.13f));
        sweep.sprite = sweepSprite;
        var scan = Box(all, "Scan Bar", Vector2.zero, new Vector2(2200, 10), new Color(accent.r, accent.g, accent.b, 0.06f));
        return new[] { sweep.rectTransform, scan.rectTransform, all };
    }

    static void AnimateBackdrop(RectTransform[] bd)
    {
        if (bd == null || bd[0] == null) return;
        float t = Time.unscaledTime;
        bd[0].localRotation = Quaternion.Euler(0, 0, -t * 40f);   // a full sweep every nine seconds
        bd[1].anchoredPosition = new Vector2(0, 560f - Mathf.Repeat(t * 90f, 1120f));   // scan bar drifts down the screen
    }
}

// Shared sprites for other UI (the card picker) so it matches the menu's look
public partial class MainMenuUI
{
    static Sprite sharedRound, sharedGlow;
    public static Sprite RoundSprite { get { if (sharedRound == null) sharedRound = MakeChamfered(32, 8); return sharedRound; } }
    public static Sprite GlowSprite { get { if (sharedGlow == null) sharedGlow = MakeGlow(128); return sharedGlow; } }
    public static Color UiCyan => Khaki;
    public static Color UiMagenta => Amber;
    public static Color UiGlass => Plate;
}

public partial class MainMenuUI
{
    static Sprite sharedSolid;
    /// The opaque dark gradient the lobby uses as its background.
    public static Sprite SolidGradientSprite
    {
        get
        {
            if (sharedSolid == null) sharedSolid = MakeGradient(new Color(0.07f, 0.08f, 0.05f), new Color(0.04f, 0.05f, 0.03f));
            return sharedSolid;
        }
    }
}
