using UnityEngine;
using UnityEngine.UI;

/// A full-screen "please wait" with the spinning logo. Call Begin("TEXT") when something slow starts and End() when it's done.
/// Calls can overlap; it stays up until every Begin has an End.
public class LoadingOverlay : MonoBehaviour
{
    static LoadingOverlay instance;
    static int busy;
    static string label = "";

    GameObject root;
    CanvasGroup group;
    Text text;
    float shown;

    public static void Begin(string what)
    {
        busy++;
        label = what;
        if (instance == null) instance = new GameObject("Loading").AddComponent<LoadingOverlay>();
    }

    public static void End() => busy = Mathf.Max(0, busy - 1);

    void Awake() { busy = Mathf.Max(busy, 0); }   // (statics survive between play sessions)

    void Build()
    {
        root = new GameObject("Loading Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        if (Camera.main != null) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = Camera.main; canvas.planeDistance = 5f; }
        else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = MainMenuUI.UiBase + 600;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        group = root.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;   // no clicking the menu while waiting

        var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(root.transform, false);
        var dr = (RectTransform)dim.transform;
        dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one; dr.offsetMin = dr.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.07f, 0.75f);

        GameLogo.Create(root.transform, new Vector2(0, 40), 260f, false, true);

        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(root.transform, false);
        var tr = (RectTransform)go.transform;
        tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0.5f, 0.5f);
        tr.anchoredPosition = new Vector2(0, -180);
        tr.sizeDelta = new Vector2(1400, 80);
        text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 56;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = MainMenuUI.Contrast(new Color(1f, 1f, 1f, 0.85f));
        text.raycastTarget = false;
        MainMenuUI.Readable(text);
    }

    void Update()
    {
        bool want = busy > 0;
        shown = Mathf.MoveTowards(shown, want ? 1f : 0f, Time.unscaledDeltaTime * 6f);

        if (shown > 0f && root == null) Build();
        if (root == null) return;

        root.SetActive(shown > 0f);
        if (shown <= 0f) return;
        group.alpha = shown;
        group.blocksRaycasts = want;
        int dots = (int)(Time.unscaledTime * 2.5f) % 4;
        text.text = label + new string('.', dots);
    }

    void OnDestroy() { if (instance == this) instance = null; }
}
