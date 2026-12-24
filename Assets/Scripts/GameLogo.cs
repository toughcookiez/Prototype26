using UnityEngine;
using UnityEngine.UI;

/// The T.A.N.K diamond in game: the pixel picture from LogoPixels (the same one as the PNGs in Assets/Sprites/Logo). With animate on
/// it is the loading icon: the diamond spins like a flipping coin. DiamondSprite() is also used for the marks on the upgrade cards.
public class GameLogo : MonoBehaviour
{
    public bool animate = true;
    RectTransform diamond;
    static Sprite diamondSprite, stampSprite, emblemSprite;

    /// size = width and height in canvas pixels. badge = draw the dark plate with a cyan border behind it (for an icon).
    public static GameLogo Create(Transform parent, Vector2 position, float size, bool badge, bool animate)
    {
        var root = NewRect(parent, "Logo", position, new Vector2(size, size));
        var logo = root.gameObject.AddComponent<GameLogo>();
        logo.animate = animate;
        logo.Build(size, badge);
        return logo;
    }

    void Build(float s, bool badge)
    {
        if (badge)
        {
            Box(transform, "Border", s, new Color(0.2f, 0.9f, 1f));
            Box(transform, "Plate", s * 0.9375f, new Color(0.03f, 0.05f, 0.12f));
        }
        var img = Box(transform, "Diamond", s, Color.white);
        img.sprite = DiamondSprite();
        diamond = img.rectTransform;
    }

    void Update()
    {
        if (!animate || diamond == null) return;
        // Spin around the vertical axis (a coin flip): the width goes 1 -> 0 -> -1 and back
        float t = Time.unscaledTime;
        float w = Mathf.Cos(t * 3.2f);
        diamond.localScale = new Vector3(Mathf.Abs(w) < 0.08f ? 0.08f * Mathf.Sign(w == 0f ? 1f : w) : w, 1f, 1f);
    }

    /// The diamond as a sprite (pixel art, point filtered, 64 x 64).
    public static Sprite DiamondSprite()
    {
        if (diamondSprite == null) diamondSprite = MakeSprite(LogoPixels.Render(false));
        return diamondSprite;
    }

    /// The military roundel (card backs): khaki and bone on transparent. Put it on an olive panel.
    public static Sprite EmblemSprite()
    {
        if (emblemSprite == null) emblemSprite = MakeSprite(LogoPixels.RenderEmblem());
        return emblemSprite;
    }

    /// An ink-stamp version of the roundel: white with worn, uneven edges. Tint it with the Image colour.
    public static Sprite StampSprite()
    {
        if (stampSprite == null) stampSprite = MakeSprite(LogoPixels.RenderEmblemStamp());
        return stampSprite;
    }

    static Sprite MakeSprite(int[] src)
    {
        int n = LogoPixels.N;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int c = src[(n - 1 - y) * n + x];   // LogoPixels rows go top-down; textures go bottom-up
                px[y * n + x] = new Color32((byte)((c >> 16) & 255), (byte)((c >> 8) & 255), (byte)(c & 255), (byte)((c >> 24) & 255));
            }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }

    // ---------------------------------------------------------------- Helpers

    static RectTransform NewRect(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    static Image Box(Transform parent, string name, float size, Color color)
    {
        var img = NewRect(parent, name, Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }
}
