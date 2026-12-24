using UnityEngine;

/// The arena biomes and their levels. A level is a list of solid boxes inside the outer walls plus an optional
/// biome mechanic. Boxes are (x, y, width, height). The playable area is x -9..9, y -5.5..5.5 and the spawn points
/// are at (+-7, +-3.5), so keep those corners clear. Layouts are symmetric so neither side has an advantage.
///
/// Biomes and their mechanic (not every level in a biome uses it):
///   Industrial - conveyor belts push tanks along.
///   Desert     - crates that bullets destroy.
///   Ice        - slippery floor: tanks slide.
///   Castle     - a pair of portals that tanks and bullets can pass through.
public static class Levels
{
    public const int Industrial = 0, Desert = 1, Ice = 2, Castle = 3;

    public struct Biome
    {
        public string name;
        public Color floor, altFloor, wall, outside;
        public Biome(string name, Color floor, Color altFloor, Color wall, Color outside)
        { this.name = name; this.floor = floor; this.altFloor = altFloor; this.wall = wall; this.outside = outside; }
    }

    public struct Belt
    {
        public Vector4 rect;   // x, y, width, height
        public Vector2 dir;    // direction it pushes
        public Belt(float x, float y, float w, float h, float dx, float dy) { rect = new Vector4(x, y, w, h); dir = new Vector2(dx, dy); }
    }

    public class Level
    {
        public string name;
        public int biome;
        public Vector4[] boxes = new Vector4[0];     // solid walls
        public Vector4[] crates = new Vector4[0];    // destructible boxes (Desert)
        public Belt[] belts = new Belt[0];           // conveyor belts (Industrial)
        public Vector2[] portals = new Vector2[0];   // exactly 2 positions when used (Castle)
        public Vector4[] ice = new Vector4[0];       // slippery ice patches (Ice): x, y, width, height
        public Vector2 hostSpawn = new Vector2(-7f, -3.5f);    // where the host (client 0) starts
        public Vector2 clientSpawn = new Vector2(7f, 3.5f);    // where the other player starts
    }

    public static readonly Biome[] Biomes =
    {
        new Biome("Industrial", new Color(0.40f, 0.41f, 0.44f), new Color(0.40f, 0.41f, 0.44f), new Color(0.20f, 0.21f, 0.24f), new Color(0.12f, 0.12f, 0.14f)),
        new Biome("Desert",     new Color(0.84f, 0.73f, 0.50f), new Color(0.84f, 0.73f, 0.50f), new Color(0.50f, 0.37f, 0.22f), new Color(0.30f, 0.23f, 0.14f)),
        new Biome("Ice",        new Color(0.45f, 0.58f, 0.72f), new Color(0.66f, 0.84f, 0.96f), new Color(0.20f, 0.31f, 0.46f), new Color(0.12f, 0.19f, 0.30f)),
        new Biome("Castle",     new Color(0.50f, 0.48f, 0.54f), new Color(0.50f, 0.48f, 0.54f), new Color(0.27f, 0.24f, 0.33f), new Color(0.13f, 0.11f, 0.17f)),
    };

    // ---- Shared layouts ----
    static readonly Vector4[] Pillars =
    {
        new Vector4(-3, 2, 1, 1), new Vector4(3, 2, 1, 1), new Vector4(-3, -2, 1, 1), new Vector4(3, -2, 1, 1), new Vector4(0, 0, 1, 1),
    };
    static readonly Vector4[] Divide =
    {
        new Vector4(0, 3.75f, 0.8f, 3.5f), new Vector4(0, -3.75f, 0.8f, 3.5f),
    };
    static readonly Vector4[] Crossroads =
    {
        new Vector4(0, 2.6f, 0.8f, 2.4f), new Vector4(0, -2.6f, 0.8f, 2.4f), new Vector4(-4.4f, 0, 2.4f, 0.8f), new Vector4(4.4f, 0, 2.4f, 0.8f),
    };
    static readonly Vector4[] Barricades =
    {
        new Vector4(-3.5f, 2, 3, 0.7f), new Vector4(3.5f, 2, 3, 0.7f), new Vector4(-3.5f, -2, 3, 0.7f), new Vector4(3.5f, -2, 3, 0.7f),
    };
    static readonly Vector4[] Zigzag =
    {
        new Vector4(-4.5f, 1.8f, 0.8f, 4.2f), new Vector4(4.5f, -1.8f, 0.8f, 4.2f), new Vector4(0, 0, 2, 0.8f),
    };
    static readonly Vector4[] Fortress =
    {
        new Vector4(0, 1.9f, 3.6f, 0.7f), new Vector4(0, -1.9f, 3.6f, 0.7f), new Vector4(-4.5f, 0, 1, 1), new Vector4(4.5f, 0, 1, 1),
    };
    // A straight line of 1.2-unit crates (a wall you have to shoot through)
    static Vector4[] CrateLine(float x, float y, int count, bool vertical)
    {
        var list = new Vector4[count];
        for (int i = 0; i < count; i++)
        {
            float o = (i - (count - 1) / 2f) * 1.2f;
            list[i] = vertical ? new Vector4(x, y + o, 1.2f, 1.2f) : new Vector4(x + o, y, 1.2f, 1.2f);
        }
        return list;
    }

    static Vector4[] Join(params Vector4[][] parts)
    {
        var all = new System.Collections.Generic.List<Vector4>();
        foreach (var p in parts) all.AddRange(p);
        return all.ToArray();
    }

    static readonly Vector4[] CenterBlock = { new Vector4(0, 0, 2.4f, 2.4f) };

    /// The built-in layouts. Used to generate the level prefabs the first time (Tools > Generate Level Prefabs), and as a
    /// fallback if Assets/Resources/Levels has no prefabs.
    public static Level[] Defaults() => new[]
    {
        // ---------------- Industrial ----------------
        new Level { name = "Assembly Line", biome = Industrial,
            boxes = new[] { new Vector4(0, 0, 1.6f, 1.6f) },
            belts = new[] { new Belt(0, 2.2f, 12, 1.4f, 1, 0), new Belt(0, -2.2f, 12, 1.4f, -1, 0) } },
        new Level { name = "Warehouse", biome = Industrial,
            boxes = new[] { Barricades[0], Barricades[1], Barricades[2], Barricades[3], new Vector4(0, 0, 1.6f, 1.6f) } },
        new Level { name = "Crusher", biome = Industrial,
            boxes = new[] { new Vector4(0, 0, 1.2f, 3.5f) },
            belts = new[] { new Belt(-3, 0, 1.4f, 8, 0, 1), new Belt(3, 0, 1.4f, 8, 0, -1) } },
        new Level { name = "Pipe Maze", biome = Industrial, boxes = Zigzag },
        new Level { name = "Turbine", biome = Industrial,
            boxes = new[] { new Vector4(0, 0, 2, 2) },
            belts = new[] { new Belt(0, 2, 5, 1.2f, 1, 0), new Belt(3.1f, 0, 1.2f, 3.2f, 0, -1), new Belt(0, -2, 5, 1.2f, -1, 0), new Belt(-3.1f, 0, 1.2f, 3.2f, 0, 1) } },

        // ---------------- Desert ----------------
        new Level { name = "Dunes", biome = Desert, boxes = Pillars },
        new Level { name = "Crate Yard", biome = Desert,
            crates = new[]
            {
                new Vector4(2, 1.4f, 1.2f, 1.2f), new Vector4(-2, 1.4f, 1.2f, 1.2f), new Vector4(2, -1.4f, 1.2f, 1.2f), new Vector4(-2, -1.4f, 1.2f, 1.2f),
                new Vector4(4.8f, 0, 1.2f, 1.2f), new Vector4(-4.8f, 0, 1.2f, 1.2f), new Vector4(0, 3.3f, 1.2f, 1.2f), new Vector4(0, -3.3f, 1.2f, 1.2f),
                new Vector4(0, 0, 1.2f, 1.2f),
            } },
        // A ring of crates around the middle: break in to get at the centre
        new Level { name = "Oasis", biome = Desert,
            crates = Join(CrateLine(0, 2.4f, 5, false), CrateLine(0, -2.4f, 5, false), CrateLine(-2.4f, 0, 3, true), CrateLine(2.4f, 0, 3, true)) },
        new Level { name = "Canyon", biome = Desert, boxes = Divide },
        // A solid wall of crates splits the arena: nobody gets across until someone shoots through
        new Level { name = "Ruins", biome = Desert, boxes = Barricades,
            crates = CrateLine(0, 0, 15, false) },
        new Level { name = "Breakthrough", biome = Desert,
            boxes = new[] { new Vector4(0, 4.9f, 1, 1.2f), new Vector4(0, -4.9f, 1, 1.2f) },
            crates = CrateLine(0, 0, 8, true) },

        // ---------------- Ice ----------------
        new Level { name = "Frozen Lake", biome = Ice, ice = new[] { new Vector4(0, 0, 9, 6.5f) } },
        new Level { name = "Ice Pillars", biome = Ice, boxes = Pillars,
            ice = new[] { new Vector4(0, 2, 12, 2.2f), new Vector4(0, -2, 12, 2.2f) } },
        new Level { name = "Snow Fort", biome = Ice, boxes = Fortress },
        new Level { name = "Glacier Pass", biome = Ice, boxes = Divide,
            ice = new[] { new Vector4(0, 0, 3.6f, 11), new Vector4(-6, 0, 2.5f, 3.5f), new Vector4(6, 0, 2.5f, 3.5f) } },
        new Level { name = "Snowfield", biome = Ice, boxes = Crossroads },

        // ---------------- Castle ----------------
        new Level { name = "Gatehouse", biome = Castle,
            // Two separate walls, each with one gate: the left wall's gate is high (y 1.6..3.4), the right wall's is low (y -3.4..-1.6)
            boxes = new[]
            {
                new Vector4(-2.5f, 4.45f, 0.8f, 2.1f), new Vector4(-2.5f, -1.95f, 0.8f, 7.1f),    // left wall
                new Vector4(2.5f, 1.95f, 0.8f, 7.1f), new Vector4(2.5f, -4.45f, 0.8f, 2.1f),      // right wall
            },
            portals = new[] { new Vector2(-4.5f, 0), new Vector2(4.5f, 0) } },
        new Level { name = "Keep", biome = Castle, boxes = Fortress },
        new Level { name = "Towers", biome = Castle, boxes = Pillars,
            portals = new[] { new Vector2(0, 4.4f), new Vector2(0, -4.4f) } },
        new Level { name = "Courtyard", biome = Castle, boxes = CenterBlock },
        new Level { name = "Labyrinth", biome = Castle, boxes = Zigzag,
            portals = new[] { new Vector2(-2.5f, 3.5f), new Vector2(2.5f, -3.5f) } },
    };

    static Level[] all;

    /// Every level in play: the prefabs in Assets/Resources/Levels (sorted by biome, then order, then name, so every
    /// machine gets the same list), or the built-in defaults if there are none.
    public static Level[] All
    {
        get
        {
            if (all == null) all = Load();
            return all;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() { all = null; }   // (statics survive between play sessions, so pick up prefab edits)

    static Level[] Load()
    {
        var layouts = Resources.LoadAll<LevelLayout>("Levels");
        if (layouts.Length == 0) return Defaults();
        System.Array.Sort(layouts, (a, b) =>
        {
            int c = a.biome.CompareTo(b.biome);
            if (c == 0) c = a.order.CompareTo(b.order);
            if (c == 0) c = string.CompareOrdinal(a.LevelName, b.LevelName);
            return c;
        });
        var list = new Level[layouts.Length];
        for (int i = 0; i < list.Length; i++) list[i] = FromLayout(layouts[i]);
        return list;
    }

    /// Reads the parts of a level prefab into the plain data the game uses.
    public static Level FromLayout(LevelLayout layout)
    {
        var level = new Level { name = layout.LevelName, biome = (int)layout.biome, hostSpawn = layout.hostSpawn, clientSpawn = layout.clientSpawn };

        var walls = layout.GetComponentsInChildren<LevelWall>();
        level.boxes = new Vector4[walls.Length];
        for (int i = 0; i < walls.Length; i++) level.boxes[i] = Box(walls[i].transform);

        var crates = layout.GetComponentsInChildren<LevelCrate>();
        level.crates = new Vector4[crates.Length];
        for (int i = 0; i < crates.Length; i++) level.crates[i] = Box(crates[i].transform);

        var ice = layout.GetComponentsInChildren<LevelIce>();
        level.ice = new Vector4[ice.Length];
        for (int i = 0; i < ice.Length; i++) level.ice[i] = Box(ice[i].transform);

        var belts = layout.GetComponentsInChildren<LevelBelt>();
        level.belts = new Belt[belts.Length];
        for (int i = 0; i < belts.Length; i++)
        {
            var b = Box(belts[i].transform);
            level.belts[i] = new Belt(b.x, b.y, b.z, b.w, belts[i].direction.x, belts[i].direction.y);
        }

        var portals = layout.GetComponentsInChildren<LevelPortal>();
        if (portals.Length == 2)
            level.portals = new[] { (Vector2)portals[0].transform.position, (Vector2)portals[1].transform.position };
        else if (portals.Length != 0)
            Debug.LogWarning($"Level '{level.name}' needs exactly 2 portals (it has {portals.Length}), so none are used.");

        return level;
    }

    static Vector4 Box(Transform t)
    {
        var p = t.position; var s = t.lossyScale;
        return new Vector4(p.x, p.y, Mathf.Abs(s.x), Mathf.Abs(s.y));
    }

    public static Level Get(int index) => All[Mathf.Clamp(index, 0, All.Length - 1)];
    public static Biome BiomeOf(Level level) => Biomes[level.biome];
}

/// What the level in play does to gameplay. ArenaTheme keeps this up to date as the level changes.
public static class LevelState
{
    public const float BeltSpeed = 2.2f;
    public static Levels.Level Current;

    /// True when this position is on an ice patch.
    public static bool Slippery(Vector2 p)
    {
        if (Current == null) return false;
        foreach (var z in Current.ice)
            if (Mathf.Abs(p.x - z.x) <= z.z * 0.5f && Mathf.Abs(p.y - z.y) <= z.w * 0.5f) return true;
        return false;
    }

    /// Velocity added by a conveyor belt at this position (zero if not on one).
    public static Vector2 BeltAt(Vector2 p)
    {
        if (Current == null) return Vector2.zero;
        foreach (var b in Current.belts)
        {
            if (Mathf.Abs(p.x - b.rect.x) <= b.rect.z * 0.5f && Mathf.Abs(p.y - b.rect.y) <= b.rect.w * 0.5f)
                return b.dir.normalized * BeltSpeed;
        }
        return Vector2.zero;
    }
}
