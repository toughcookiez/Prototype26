using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// The Qubit developer splash, shown once when the game starts, on top of everything (including the main menu being built behind it).
/// The cube rolls in from the top right, settles, looks left, right, back to the middle and blinks, and the name pops up letter by letter as it does.
/// After a moment the logo shrinks and drops away, the splash waits for the main menu to be up behind it, and fades out to reveal it.
/// Any key or click skips ahead. It creates itself (no scene setup) and draws as a screen-space overlay, so the retro post-effect never touches it.
///
/// The cube is a real little 3D cube: six flat-coloured faces turned with a matrix and drawn as a UI mesh (see CubeGraphic), with the eyes
/// drawn on its left face. That is what lets it roll. It is drawn with the same isometric angles as the flat logo, so once it stops it is the logo.
/// Only the name is pictures: Assets/Resources/QubitSplash/Qubit_t0 .. Qubit_t4 (one per letter).
public class QubitSplash : MonoBehaviour
{
    // ---- Tuning ----
    static readonly Color Background = new Color(0.03f, 0.05f, 0.12f);   // the same night blue as the main menu
    const float LogoHeight = 820f;      // height of the whole logo in canvas pixels (the canvas is 1920 x 1080)
    const float FadeIn = 0.25f, FlipTime = 0.3f, SettleTime = 0.45f, NameTime = 1f, Hold = 0.35f, LookTime = 0.32f, LookHold = 0.4f, BlinkTime = 0.2f, EndHold = 1.3f, ExitTime = 0.65f, FadeOut = 0.8f, MenuWait = 3f;
    const float LookRight = 14f / 210f, LookLeft = 20f / 210f;   // how far the pupils slide, as a fraction of the cube's side (left is longer: the right eye overlaps the left pupil)
    const float BlinkAxis = 70f;   // degrees on screen (y up, 90 = straight up and down): the direction the eyelids close along. The eye ovals' true short axis is about 37
    const float LetterDelay = 0.11f, LetterTime = 0.55f;   // each letter of the name starts this much later (as a fraction of NameTime) and takes this long
    const float Squash = 0.1f;     // how much the cube squashes when it lands

    // ---- The cube, in the same isometric angles as the flat logo (logo units; the artwork is 800 x 920, y up from its centre) ----
    const float ArtH = 920f;
    static readonly Vector2 Eu = new Vector2(210f, -120f);   // screen movement of one cube side along u (towards the lower right)
    static readonly Vector2 Ey = new Vector2(0f, 240f);      // ... along y (up)
    static readonly Vector2 Ev = new Vector2(210f, 120f);    // ... along v (towards the upper right, away from us: the cube rolls in from there, towards -v)
    const float CubeScale = 1.15f;                           // the cube is drawn this much bigger than its raw size
    static readonly Vector2 CubeCentre = new Vector2(0f, 90f);   // where the cube rests, relative to the centre of the logo
    static readonly Vector3 View = new Vector3(1f, 1f, -1f).normalized;   // direction towards the viewer, in cube space: a face is seen if it points this way
    const float FringePx = 1.5f;   // soft anti-aliased fringe around the outline of the cube

    static readonly Color32 TopCol = new Color32(0x67, 0xe8, 0xf9, 255), SideCol = new Color32(0x6d, 0x28, 0xd9, 255), FrontCol = new Color32(0x08, 0x91, 0xb2, 255);
    static readonly Color32 Ink = new Color32(0x0b, 0x10, 0x20, 255);

    // ---- The eyes, on the cube's -v face. Positions are fractions of the cube's side, from the middle of the face ----
    const float EyeRadius = 0.23f;
    static readonly Vector2 LeftEye = new Vector2(-0.205f, 0f), RightEye = new Vector2(0.148f, 0f);
    static readonly Vector2 LeftPupil = new Vector2(0.029f, 0f), RightPupil = new Vector2(0.038f, -0.008f);   // resting place, from their eye
    static readonly Vector2 PupilHalf = new Vector2(0.04f, 0.054f);

    class Face { public int[] c = new int[4]; public Vector3 n; public Color32 col; }
    static readonly Face[] Faces = MakeFaces();

    // The name is five pictures, one per letter, each as big as the whole logo. These are the middle of each letter (logo units, y down), so it can turn and grow from there
    static readonly Vector2[] LetterCentre = { new Vector2(186.3f, 800f), new Vector2(338.1f, 800f), new Vector2(468.8f, 800f), new Vector2(565.3f, 800f), new Vector2(648.5f, 800f) };

    static bool shown;

    /// True from the moment the splash starts until it has fully faded away. The music waits for this to end.
    public static bool Active { get; private set; }

    CanvasGroup group;
    CubeGraphic faces, eyes;
    Image[] letters;
    float k;                 // logo units -> canvas pixels
    Vector2 centrePx;        // where the cube rests (canvas pixels from the middle)
    float scalePx;           // canvas pixels per logo unit for the cube
    int flips;               // how many times it rolls
    bool skip;

    // Pose, changed by the animation
    Matrix4x4 model = Matrix4x4.identity;   // cube space -> world (u, y, v)
    float squashY = 1f;
    float cubeScale = 1f;    // 1 = full size; the cube shrinks to 0 as the logo leaves
    float lookFx;            // how far the pupils have slid (fraction of the side, + = towards the right)
    float open = 1f;         // 1 = eyes open, 0 = shut
    Vector2 blinkDir;        // the eyelid direction, in the face's own (u, y) coordinates

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { shown = false; Active = false; }   // (statics survive between play sessions when domain reload is off)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (shown || Application.isBatchMode) return;
        shown = true;
        Active = true;
        new GameObject("Qubit Splash").AddComponent<QubitSplash>();
    }

    void OnDestroy() { Active = false; }

    void Start()
    {
        var nameSprites = new Sprite[LetterCentre.Length];
        for (int i = 0; i < nameSprites.Length; i++)
        {
            nameSprites[i] = Resources.Load<Sprite>("QubitSplash/Qubit_t" + i);
            if (nameSprites[i] == null) { Debug.LogWarning("QubitSplash: Qubit_t" + i + " is missing in Assets/Resources/QubitSplash"); Destroy(gameObject); return; }
        }

        try { Build(nameSprites); }
        catch (System.Exception e) { Debug.LogException(e); Destroy(gameObject); return; }   // (never leave the screen covered if something is wrong)
        StartCoroutine(Play());
    }

    void LateUpdate()
    {
        if (faces == null) return;
        faces.SetVerticesDirty();
        eyes.SetVerticesDirty();
    }

    void Build(Sprite[] nameSprites)
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;   // above every other canvas
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        group = canvasGo.GetComponent<CanvasGroup>();   // blocks clicks to the menu underneath until it fades out

        var bg = MakeImage(canvasGo.transform, "Background", null, Vector2.zero, Vector2.zero);
        bg.color = Background;
        bg.raycastTarget = true;   // swallows clicks so nothing in the menu behind can be pressed
        bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
        bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;

        k = LogoHeight / ArtH;
        scalePx = CubeScale * k;
        centrePx = CubeCentre * k;
        blinkDir = FaceDirection(BlinkAxis);

        // The name, one picture per letter (together they are the logo's text), hidden until the cube blinks
        letters = new Image[nameSprites.Length];
        for (int i = 0; i < letters.Length; i++)
        {
            var size = new Vector2(800f * k, ArtH * k);
            letters[i] = MakeImage(canvasGo.transform, "Letter " + i, nameSprites[i], Vector2.zero, size);
            var pivot = new Vector2(LetterCentre[i].x / 800f, 1f - LetterCentre[i].y / ArtH);   // turn and grow around the middle of the letter...
            var rt = letters[i].rectTransform;
            rt.pivot = pivot;
            rt.anchoredPosition = new Vector2((pivot.x - 0.5f) * size.x, (pivot.y - 0.5f) * size.y);   // ...while the picture stays in place
            SetLetter(i, 0f);
        }

        // The cube and its eyes
        faces = MakeGraphic(canvasGo.transform, "Cube", null, PopulateFaces);
        eyes = MakeGraphic(canvasGo.transform, "Eyes", MakeEyeTexture(), PopulateEyes);

        flips = FlipsToCome(canvasGo);
        SetRoll(0f);
        group.alpha = 0f;
    }

    // ---------------------------------------------------------------- Animation

    IEnumerator Play()
    {
        yield return Sequence();   // (after a skip every step ends at once, so this returns quickly)
        yield return LeaveLogo();
        yield return WaitForMenu();
        yield return FadeAway();
    }

    IEnumerator Sequence()
    {
        // Fade in the (empty) background, then roll in
        yield return Tween(FadeIn, t => group.alpha = t);
        float rollTime = FlipTime * flips + 0.5f;
        yield return Tween(rollTime, t =>
        {
            float eased = 1f - Mathf.Pow(1f - t, 2.2f);   // quick at first, slowing to a stop
            SetRoll(flips * eased);
        });
        SetRoll(flips);

        // Land: squash and spring back
        yield return Tween(SettleTime, t => squashY = 1f - Squash * Mathf.Sin(t * Mathf.PI) * (1f - t));
        squashY = 1f;
        yield return Wait(Hold);

        // Look left, right, then back to the middle
        yield return Look(0f, -1f);
        yield return Wait(LookHold);
        yield return Look(-1f, 1f);
        yield return Wait(LookHold);
        yield return Look(1f, 0f);
        yield return Wait(0.35f);

        // Blink, and the name pops up as the eyes close
        StartCoroutine(PopName());
        yield return Tween(BlinkTime, t =>
        {
            float o = Mathf.Abs(t * 2f - 1f);   // 1 -> 0 -> 1
            open = Mathf.Lerp(0.06f, 1f, o * o);
        });
        open = 1f;
        yield return Wait(EndHold);
    }

    /// The name: the letters pop up one after another, each rising, spinning a little and growing with a spring.
    IEnumerator PopName()
    {
        yield return Tween(NameTime, t =>
        {
            for (int i = 0; i < letters.Length; i++) SetLetter(i, Mathf.Clamp01((t - i * LetterDelay) / LetterTime));
        });
        if (skip) yield break;   // (skipped: leave the name as it is while the splash fades)
        for (int i = 0; i < letters.Length; i++) SetLetter(i, 1f);
    }

    /// One letter at u (0 = hidden below, 1 = in place).
    void SetLetter(int i, float u)
    {
        float rise = 1f - Mathf.Pow(1f - u, 3f);
        var rt = letters[i].rectTransform;
        letters[i].color = new Color(1, 1, 1, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 2f)));
        rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.3f, 1f, EaseOutBack(u));
        rt.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 16f * (1f - rise));
        var rest = new Vector2((rt.pivot.x - 0.5f) * 800f * k, (rt.pivot.y - 0.5f) * ArtH * k);
        rt.anchoredPosition = rest + new Vector2(0f, -90f * (1f - rise));
    }

    /// The logo goes away: the letters drop out one after another (last first) while the cube springs up a little and shrinks to nothing.
    IEnumerator LeaveLogo()
    {
        float time = skip ? 0.2f : ExitTime;
        yield return Tween(time, t =>
        {
            for (int i = 0; i < letters.Length; i++)
                SetLetter(i, 1f - Mathf.Clamp01((t * 1.15f - (letters.Length - 1 - i) * 0.07f) / 0.35f));
            const float c1 = 1.4f, c3 = c1 + 1f;   // "ease in back": a small wind-up, then it goes
            float back = c3 * t * t * t - c1 * t * t;
            cubeScale = Mathf.Max(0f, 1f - back);
            var fade = new Color(1, 1, 1, 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.65f)));
            faces.color = fade; eyes.color = fade;
        }, false);
        cubeScale = 0f;
        foreach (var l in letters) l.color = Color.clear;
    }

    /// Give the main menu a moment to build itself behind the splash (it builds as soon as the game is idle), so the fade reveals a finished menu.
    IEnumerator WaitForMenu()
    {
        float waited = 0f;
        while (waited < MenuWait)
        {
            var menu = GameObject.Find("Main Menu");
            if (menu != null && menu.activeInHierarchy) break;
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
    }

    IEnumerator FadeAway()
    {
        Active = false;   // the music fades in as the menu is revealed
        group.blocksRaycasts = false;
        float from = group.alpha;
        yield return Tween(FadeOut, t => group.alpha = Mathf.Lerp(from, 0f, Mathf.SmoothStep(0, 1, t)), false);
        Destroy(gameObject);
    }

    /// Slide both pupils from one look position to another (-1 = left, 0 = centre, 1 = right).
    IEnumerator Look(float from, float to)
    {
        yield return Tween(LookTime, t =>
        {
            float x = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t));
            lookFx = x >= 0f ? x * LookRight : x * LookLeft;
        });
    }

    /// The cube's pose after rolling p sides (0 = where it starts, off screen to the top right; flips = resting in the logo).
    /// Each roll turns the cube a quarter turn about its lower left edge. The start is turned back by the same total, so it ends upright.
    void SetRoll(float p)
    {
        int i = Mathf.Min(flips - 1, Mathf.FloorToInt(p));
        float theta = 90f * (p - i);
        var centre = new Vector3(0f, 0f, flips - i);                            // where the cube sits before this roll
        var rest = Matrix4x4.Rotate(Quaternion.Euler(90f * (flips - i), 0f, 0f));   // how it is turned before this roll
        var pivot = new Vector3(0f, -0.5f, centre.z - 0.5f);                    // the edge it tips over
        model = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(-theta, 0f, 0f)) * Matrix4x4.Translate(-pivot)
              * Matrix4x4.Translate(centre) * rest;
    }

    /// How many rolls it takes to start fully off screen (works for any screen shape).
    int FlipsToCome(GameObject canvasGo)
    {
        float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
        float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(sw / 1920f, 2f), Mathf.Log(sh / 1080f, 2f), 0.5f));   // the canvas scaler's own maths
        float halfW = sw / scale * 0.5f, halfH = sh / scale * 0.5f;
        float halfX = 210f * scalePx, halfY = 240f * scalePx;   // half the size of the cube on screen
        for (int n = 3; n < 16; n++)
        {
            var start = centrePx + scalePx * n * Ev;
            if (start.x - halfX > halfW || start.y - halfY > halfH) return n;
        }
        return 16;
    }

    // ---------------------------------------------------------------- Drawing the cube

    static Face[] MakeFaces()
    {
        var list = new List<Face>();
        int[,] around = { { 0, 0 }, { 1, 0 }, { 1, 1 }, { 0, 1 } };
        for (int a = 0; a < 3; a++)
            for (int s = 0; s < 2; s++)
            {
                int b = (a + 1) % 3, c = (a + 2) % 3;
                var f = new Face();
                for (int i = 0; i < 4; i++)
                {
                    var bits = new int[3];
                    bits[a] = s; bits[b] = around[i, 0]; bits[c] = around[i, 1];
                    f.c[i] = bits[0] + 2 * bits[1] + 4 * bits[2];
                }
                f.n[a] = s == 1 ? 1f : -1f;
                f.col = a == 0 ? SideCol : a == 1 ? TopCol : FrontCol;
                list.Add(f);
            }
        return list.ToArray();
    }

    static Vector3 Corner(int i) => new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f);

    Vector2 Project(Vector3 w)
    {
        w.y = -0.5f + (w.y + 0.5f) * squashY;   // squash about the floor
        return centrePx + cubeScale * scalePx * (w.x * Eu + w.y * Ey + w.z * Ev);
    }

    Vector2 ProjectCube(Vector3 local) => Project(model.MultiplyPoint3x4(local));

    bool Seen(Vector3 normal) => Vector3.Dot(model.MultiplyVector(normal), View) > 0.02f;

    readonly Vector2[] corner = new Vector2[8];
    readonly Dictionary<int, int> edgeCount = new Dictionary<int, int>();
    readonly List<Face> seen = new List<Face>();

    void PopulateFaces(VertexHelper vh)
    {
        for (int i = 0; i < 8; i++) corner[i] = ProjectCube(Corner(i));
        edgeCount.Clear(); seen.Clear();

        foreach (var f in Faces)
        {
            if (!Seen(f.n)) continue;
            seen.Add(f);
            int at = vh.currentVertCount;
            for (int i = 0; i < 4; i++) vh.AddVert(corner[f.c[i]], f.col, Vector2.zero);
            vh.AddTriangle(at, at + 1, at + 2); vh.AddTriangle(at, at + 2, at + 3);
            for (int i = 0; i < 4; i++)
            {
                int a = f.c[i], b = f.c[(i + 1) % 4];
                int key = Mathf.Min(a, b) * 8 + Mathf.Max(a, b);
                edgeCount[key] = edgeCount.TryGetValue(key, out int n) ? n + 1 : 1;
            }
        }

        // A faint, fading fringe along the outline only (the seams between faces are drawn tight, with no fringe)
        foreach (var f in seen)
        {
            var mid = (corner[f.c[0]] + corner[f.c[1]] + corner[f.c[2]] + corner[f.c[3]]) * 0.25f;
            var clear = new Color32(f.col.r, f.col.g, f.col.b, 0);
            for (int i = 0; i < 4; i++)
            {
                int a = f.c[i], b = f.c[(i + 1) % 4];
                if (edgeCount[Mathf.Min(a, b) * 8 + Mathf.Max(a, b)] != 1) continue;
                Vector2 p0 = corner[a], p1 = corner[b];
                var d = (p1 - p0).normalized;
                var perp = new Vector2(-d.y, d.x);
                if (Vector2.Dot(perp, (p0 + p1) * 0.5f - mid) < 0f) perp = -perp;
                int at = vh.currentVertCount;
                vh.AddVert(p0, f.col, Vector2.zero); vh.AddVert(p1, f.col, Vector2.zero);
                vh.AddVert(p1 + perp * FringePx, clear, Vector2.zero); vh.AddVert(p0 + perp * FringePx, clear, Vector2.zero);
                vh.AddTriangle(at, at + 1, at + 2); vh.AddTriangle(at, at + 2, at + 3);
            }
        }
    }

    void PopulateEyes(VertexHelper vh)
    {
        if (!Seen(new Vector3(0f, 0f, -1f))) return;   // the eyes face is turned away
        DrawEye(vh, LeftEye, LeftPupil);
        DrawEye(vh, RightEye, RightPupil);   // second, so it overlaps the left eye
    }

    void DrawEye(VertexHelper vh, Vector2 at, Vector2 pupilRest)
    {
        FaceQuad(vh, at, Vector2.zero, new Vector2(EyeRadius, EyeRadius), Color.white, 0f, 0.5f);
        FaceQuad(vh, at, pupilRest + new Vector2(lookFx, 0f), PupilHalf, Ink, 0.5f, 1f);
    }

    /// A square picture on the face of the cube, squashed along the eyelid direction while blinking.
    /// at = middle of the eye, offset = where the picture sits from there, both on the face (a fraction of the cube's side).
    void FaceQuad(VertexHelper vh, Vector2 at, Vector2 offset, Vector2 half, Color32 col, float u0, float u1)
    {
        int start = vh.currentVertCount;
        for (int i = 0; i < 4; i++)
        {
            float sx = (i == 0 || i == 1) ? -1f : 1f, sy = (i == 1 || i == 2) ? 1f : -1f;
            var rel = offset + new Vector2(sx * half.x, sy * half.y);
            rel -= (1f - open) * Vector2.Dot(rel, blinkDir) * blinkDir;   // close the lid
            var p = at + rel;
            var uv = new Vector2(sx < 0 ? u0 : u1, sy < 0 ? 0f : 1f);
            vh.AddVert(ProjectCube(new Vector3(p.x, p.y, -0.5f)), col, uv);
        }
        vh.AddTriangle(start, start + 1, start + 2); vh.AddTriangle(start, start + 2, start + 3);
    }

    /// The direction on the face (its own u, y) that looks like the given angle on screen when the cube is upright.
    static Vector2 FaceDirection(float screenDegrees)
    {
        float a = screenDegrees * Mathf.Deg2Rad;
        float dx = Mathf.Cos(a) / Eu.x;
        float dy = (Mathf.Sin(a) - Eu.y * dx) / Ey.y;
        return new Vector2(dx, dy).normalized;
    }

    /// One small picture holding both shapes: the left half is an eye (white with a dark rim), the right half a plain disc (tinted for the pupils).
    static Texture2D MakeEyeTexture()
    {
        const int W = 256, H = 128;
        const float R = 60f, Inner = R * 0.89f;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                bool pupilCell = x >= H;
                float d = Mathf.Sqrt(Mathf.Pow((x % H) + 0.5f - H * 0.5f, 2f) + Mathf.Pow(y + 0.5f - H * 0.5f, 2f));
                float outer = Mathf.Clamp01(R - d + 0.5f);
                var c = pupilCell ? new Color(1, 1, 1, outer) : Color.Lerp(new Color(Ink.r / 255f, Ink.g / 255f, Ink.b / 255f, outer), new Color(1, 1, 1, outer), Mathf.Clamp01(Inner - d + 0.5f));
                if (outer <= 0f) c = pupilCell ? new Color(1, 1, 1, 0) : new Color(Ink.r / 255f, Ink.g / 255f, Ink.b / 255f, 0);
                px[y * W + x] = c;
            }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    static CubeGraphic MakeGraphic(Transform parent, string name, Texture tex, System.Action<VertexHelper> populate)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CubeGraphic));   // (the CanvasRenderer is what actually draws it)
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;   // (the middle of this rectangle is the middle of the screen)
        var g = go.GetComponent<CubeGraphic>();
        g.raycastTarget = false;
        g.texture = tex;
        g.populate = populate;
        return g;
    }

    // ---------------------------------------------------------------- Helpers

    /// Runs step(0..1) over the given time. After a key press or click it ends at once, so the whole sequence collapses to the fade-out.
    IEnumerator Tween(float seconds, System.Action<float> step, bool canSkip = true)
    {
        float t = 0f;
        while (t < 1f)
        {
            if (canSkip && SkipPressed()) yield break;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
            step(t);
            yield return null;
        }
    }

    IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            if (SkipPressed()) yield break;
            yield return null;
        }
    }

    bool SkipPressed()
    {
        if (skip) return true;
        var kb = Keyboard.current; var mouse = Mouse.current; var touch = Touchscreen.current;
        skip = (kb != null && kb.anyKey.wasPressedThisFrame)
            || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            || (touch != null && touch.primaryTouch.press.wasPressedThisFrame);
        return skip;
    }

    static float EaseOutBack(float t)
    {
        const float c1 = 1.4f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    static Image MakeImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }
}
