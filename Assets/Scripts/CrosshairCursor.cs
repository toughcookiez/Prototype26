using UnityEngine;

/// Replaces the mouse cursor with a small, chunky pixel-art target (drawn in code, so there is no image to import).
public static class CrosshairCursor
{
    const int Grid = 17;     // the art is drawn on a 17x17 pixel grid...
    const int Scale = 2;     // ...and every art pixel is shown as 2x2 screen pixels (raise for chunkier / bigger)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Apply()
    {
        var tex = Build();
        float centre = Grid * Scale / 2f;
        Cursor.SetCursor(tex, new Vector2(centre, centre), CursorMode.Auto);   // the hotspot is the middle of the target
    }

    static Texture2D Build()
    {
        // The shape: a ring, four short ticks and a single centre pixel
        var shape = new bool[Grid, Grid];
        int c = Grid / 2;
        for (int y = 0; y < Grid; y++)
            for (int x = 0; x < Grid; x++)
            {
                int dx = x - c, dy = y - c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                bool ring = Mathf.Abs(r - 4.6f) <= 0.55f;
                bool tickH = dy == 0 && Mathf.Abs(dx) >= 3 && Mathf.Abs(dx) <= 7;
                bool tickV = dx == 0 && Mathf.Abs(dy) >= 3 && Mathf.Abs(dy) <= 7;
                bool dot = dx == 0 && dy == 0;
                shape[x, y] = ring || tickH || tickV || dot;
            }

        var fill = new Color(0.85f, 1f, 1f, 1f);
        var outline = new Color(0.02f, 0.04f, 0.1f, 1f);
        var clear = new Color(0, 0, 0, 0);

        int size = Grid * Scale;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < Grid; y++)
            for (int x = 0; x < Grid; x++)
            {
                Color col = clear;
                if (shape[x, y]) col = fill;
                else
                {
                    // One art pixel of dark edge (touching sides only) so it shows on any background
                    if ((x > 0 && shape[x - 1, y]) || (x < Grid - 1 && shape[x + 1, y]) || (y > 0 && shape[x, y - 1]) || (y < Grid - 1 && shape[x, y + 1]))
                        col = outline;
                }
                for (int sy = 0; sy < Scale; sy++)
                    for (int sx = 0; sx < Scale; sx++)
                        tex.SetPixel(x * Scale + sx, y * Scale + sy, col);
            }
        tex.Apply();
        return tex;
    }
}
