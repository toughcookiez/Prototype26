using UnityEngine;
using UnityEngine.UI;

/// A loading screen that never finishes (for the trailer). Just the word LOADING with 1 dot, then 2, then 3, then 1 again...
/// Runs on its own in the InfiniteLoading scene. Everything is a field on this component.
public class InfiniteLoadingScreen : MonoBehaviour
{
    [SerializeField] string label = "LOADING";
    [SerializeField] int maxDots = 3;
    [SerializeField] float secondsPerDot = 0.5f;
    [SerializeField] Color background = new Color(0.02f, 0.03f, 0.07f, 1f);
    [SerializeField] Color textColor = new Color(1f, 1f, 1f, 0.9f);
    [SerializeField] int fontSize = 56;
    [SerializeField] bool hideCursor = true;
    [SerializeField] bool gameMusic = false;   // the real music is off by default: add your own in the edit

    Text text;
    float startTime;

    void Start()
    {
        // The game boots a splash screen and music player in every scene; this scene wants neither
        var splash = FindFirstObjectByType<QubitSplash>();
        if (splash != null) DestroyImmediate(splash.gameObject);
        if (!gameMusic)
        {
            var music = FindFirstObjectByType<MusicPlayer>();
            if (music != null) DestroyImmediate(music.gameObject);
        }
        if (hideCursor) Cursor.visible = false;

        Build();
        startTime = Time.time;
    }

    void Build()
    {
        // A screen-space overlay is drawn after the retro post-processing, so the text and colours are exactly as set here
        var canvasGo = new GameObject("Loading Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(canvasGo.transform, false);
        var br = (RectTransform)bg.transform;
        br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = background;
        img.raycastTarget = false;

        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(canvasGo.transform, false);
        var tr = (RectTransform)go.transform;
        tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0.5f, 0.5f);
        tr.anchoredPosition = Vector2.zero;
        tr.sizeDelta = new Vector2(1400, 120);
        text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.supportRichText = true;
        text.color = MainMenuUI.Contrast(textColor);
        text.raycastTarget = false;
        MainMenuUI.Readable(text);   // the game's retro text look
        Refresh(1);
    }

    void Update()
    {
        if (text == null) return;
        // 1, 2, 3, 1, 2, 3... (the first dot shows right away)
        int dots = 1 + (int)((Time.time - startTime) / Mathf.Max(0.05f, secondsPerDot)) % Mathf.Max(1, maxDots);
        Refresh(dots);
    }

    // The dots that aren't showing yet are still there but invisible, so the word never shifts sideways as the dots change
    void Refresh(int dots)
    {
        text.text = label + new string('.', dots) + "<color=#00000000>" + new string('.', maxDots - dots) + "</color>";
    }
}
