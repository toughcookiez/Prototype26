using System;

/// The T.A.N.K logo as a 64 x 64 pixel picture: a playing-card diamond (cyan, lit from the top left) with a smaller magenta
/// diamond inside it and a dark sticker outline. Written without Unity types so the same code makes the in-game picture
/// (GameLogo) and the PNG files in Assets/Sprites/Logo. (Keep it plain C# 5: PowerShell compiles it.)
///
/// Pixels are ARGB ints in rows from the TOP down; 0 means transparent.
public static class LogoPixels
{
    public const int N = 64;

    static readonly int Navy = Rgb(6, 10, 28);
    static readonly int Cyan = Rgb(51, 230, 255), CyanShade = Rgb(22, 150, 185), CyanPale = Rgb(190, 250, 255);
    static readonly int Mag = Rgb(255, 77, 230), MagShade = Rgb(170, 34, 150), MagPale = Rgb(255, 204, 247);
    static readonly int Hot = Rgb(255, 255, 255);
    static readonly int Plate = Rgb(8, 13, 31);

    static int Rgb(int r, int g, int b) { return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b; }

    /// plate adds a dark square with a cyan border behind the diamond (for an app icon).
    public static int[] Render(bool plate)
    {
        var px = new int[N * N];
        if (plate)
        {
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    px[y * N + x] = (x < 2 || y < 2 || x >= N - 2 || y >= N - 2) ? Cyan : Plate;
        }
        var d = Diamond();
        for (int i = 0; i < px.Length; i++) if (d[i] != 0) px[i] = d[i];
        return px;
    }

    static int[] Diamond()
    {
        var px = new int[N * N];
        const double cx = 32, cy = 32;

        // Outer diamond: lit on the left, shaded on the right, with a bright edge along the top left
        var outer = Mask();
        Diamond(outer, cx, cy, 19.5, 26.5);
        Paint(px, outer, Cyan);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                if (!outer[y * N + x]) continue;
                double px0 = x + 0.5, py0 = y + 0.5;
                double edge = Math.Abs(px0 - cx) / 19.5 + Math.Abs(py0 - cy) / 26.5;   // 1 at the edge, 0 in the middle
                if (px0 >= cx) px[y * N + x] = CyanShade;
                if (px0 < cx && py0 < cy && edge >= 0.80 && edge <= 0.93) px[y * N + x] = CyanPale;
            }

        // Inner diamond
        var inner = Mask();
        Diamond(inner, cx, cy, 9.0, 12.5);
        Paint(px, inner, Mag);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                if (!inner[y * N + x]) continue;
                double px0 = x + 0.5, py0 = y + 0.5;
                double edge = Math.Abs(px0 - cx) / 9.0 + Math.Abs(py0 - cy) / 12.5;
                if (px0 >= cx) px[y * N + x] = MagShade;
                if (px0 < cx && py0 < cy && edge >= 0.70) px[y * N + x] = MagPale;
            }

        // A little sparkle on the top left
        int[] sx = { 22, 21, 22, 23, 22 };
        int[] sy = { 19, 20, 20, 20, 21 };
        for (int i = 0; i < sx.Length; i++) px[sy[i] * N + sx[i]] = Hot;

        Outline(px, 2);
        return px;
    }

    /// A rubber-stamp mark: a double ring around a hollow diamond with a solid diamond in the middle, in plain white ink with
    /// worn, patchy edges (more worn towards the bottom right). Colour it with the Image tint.
    public static int[] RenderStamp()
    {
        var px = new int[N * N];
        const double cx = 32, cy = 32;
        int ink = Rgb(255, 255, 255);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
                double rad = Math.Sqrt(dx * dx + dy * dy);
                double dia = Math.Abs(dx) / 17.0 + Math.Abs(dy) / 24.0;
                bool on = (rad >= 27.5 && rad <= 31.5)            // outer ring
                       || (rad >= 23.6 && rad <= 25.6)            // thin inner ring
                       || (dia >= 0.72 && dia <= 1.0 && rad < 23.0)   // hollow diamond
                       || dia <= 0.40;                             // solid middle
                if (!on) continue;

                // Wear: chunky patches and single specks, heavier towards the bottom right
                double wear = (x + y) / (2.0 * N);
                if (Noise(x / 2, y / 2, 1) < 0.02 + 0.10 * wear) continue;
                if (Noise(x, y, 2) < 0.01 + 0.03 * wear) continue;
                px[y * N + x] = ink;
            }
        return px;
    }


    // ---------------------------------------------------------------- Military roundel (card backs and the pick stamp)

    static readonly int Khaki = Rgb(218, 206, 160), Tan = Rgb(168, 156, 108), Bone = Rgb(238, 232, 205);

    /// Mask of the roundel: 1 = thick stencil ring (with four bridges), 2 = thin inner ring, 3 = star, 0 = empty.
    static int[] EmblemMask()
    {
        var m = new int[N * N];
        double[] sx = new double[10], sy = new double[10];
        for (int i = 0; i < 10; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 5, r = (i % 2 == 0) ? 18.5 : 7.4;
            sx[i] = 32 + Math.Cos(a) * r; sy[i] = 33.4 + Math.Sin(a) * r;
        }
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                double fx = x + 0.5 - 32, fy = y + 0.5 - 32, d = Math.Sqrt(fx * fx + fy * fy);
                int v = 0;
                if (d >= 25 && d <= 30) { if (!(Math.Abs(fx) < 1.4 || Math.Abs(fy) < 1.4)) v = 1; }
                else if (d >= 22.2 && d <= 23.4) v = 2;
                else if (d < 22 && InPoly(sx, sy, x + 0.5, y + 0.5)) v = 3;
                m[y * N + x] = v;
            }
        return m;
    }

    static bool InPoly(double[] px, double[] py, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = px.Length - 1; i < px.Length; j = i++)
            if (((py[i] > y) != (py[j] > y)) && (x < (px[j] - px[i]) * (y - py[i]) / (py[j] - py[i]) + px[i])) inside = !inside;
        return inside;
    }

    /// The roundel in khaki and bone on a transparent background (put it on an olive panel).
    public static int[] RenderEmblem()
    {
        var m = EmblemMask();
        var px = new int[N * N];
        for (int i = 0; i < px.Length; i++) px[i] = m[i] == 1 ? Khaki : m[i] == 2 ? Tan : m[i] == 3 ? Bone : 0;
        return px;
    }

    /// The same roundel as a worn white ink stamp (tint it with the Image colour).
    public static int[] RenderEmblemStamp()
    {
        var m = EmblemMask();
        var px = new int[N * N];
        int ink = Rgb(255, 255, 255);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                if (m[y * N + x] == 0) continue;
                double wear = (x + y) / (2.0 * N);
                if (Noise(x / 2, y / 2, 1) < 0.02 + 0.10 * wear) continue;
                if (Noise(x, y, 2) < 0.01 + 0.03 * wear) continue;
                px[y * N + x] = ink;
            }
        return px;
    }
    static double Noise(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 144665;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0xFFFF) / 65535.0;
        }
    }

    // ---------------------------------------------------------------- Drawing helpers

    static bool[] Mask() { return new bool[N * N]; }

    static void Paint(int[] px, bool[] m, int color)
    {
        for (int i = 0; i < m.Length; i++) if (m[i]) px[i] = color;
    }

    static void Diamond(bool[] m, double cx, double cy, double halfW, double halfH)
    {
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                if (Math.Abs(x + 0.5 - cx) / halfW + Math.Abs(y + 0.5 - cy) / halfH <= 1.0) m[y * N + x] = true;
    }

    /// A dark sticker outline of the given thickness around everything that is already painted.
    static void Outline(int[] px, int thickness)
    {
        var edge = new bool[px.Length];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                if (px[y * N + x] != 0) continue;
                bool near = false;
                for (int dy = -thickness; dy <= thickness && !near; dy++)
                    for (int dx = -thickness; dx <= thickness && !near; dx++)
                    {
                        if (dx * dx + dy * dy > thickness * thickness + 1) continue;
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < N && ny < N && px[ny * N + nx] != 0) near = true;
                    }
                edge[y * N + x] = near;
            }
        for (int i = 0; i < px.Length; i++) if (edge[i]) px[i] = Navy;
    }
}
