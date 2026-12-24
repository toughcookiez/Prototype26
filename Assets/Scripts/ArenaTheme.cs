using System.Collections.Generic;
using UnityEngine;

/// Builds the arena in code at startup: floor and walls coloured for the current biome, then the obstacles and the
/// biome mechanic (conveyor belts, crates, portals) for the level the server picked.
/// Everything is local to each client but deterministic, so both players see the same arena.
public class ArenaTheme : MonoBehaviour
{
    static ArenaTheme instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<ArenaTheme>() != null) return;
        new GameObject("Arena Theme").AddComponent<ArenaTheme>();
    }

    Sprite square;
    SpriteRenderer floor;
    readonly List<SpriteRenderer> walls = new List<SpriteRenderer>();
    Transform levelRoot;
    int builtLevel = -1;

    readonly Dictionary<int, Crate> crates = new Dictionary<int, Crate>();
    readonly List<BeltVisual> beltVisuals = new List<BeltVisual>();

    class BeltVisual { public Vector4 rect; public Vector2 dir; public Transform[] chevrons; public SpriteRenderer[] renderers; }

    void Awake() => instance = this;

    void Start()
    {
        square = Sprite.Create(TankController.GetSquare(), new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);   // 1 unit square

        // Find the walls and the area they enclose
        Bounds all = default; bool first = true;
        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (!sr.name.StartsWith("Wall")) continue;
            walls.Add(sr);
            sr.sortingOrder = -3;   // keep walls under the tanks and effects
            if (first) { all = sr.bounds; first = false; } else all.Encapsulate(sr.bounds);
        }
        if (walls.Count == 0) return;

        var ground = new GameObject("Ground").transform;
        ground.SetParent(transform, false);
        floor = Quad(ground, all.center, all.size, Color.gray, -20);

        ApplyBiome(Levels.Biomes[Levels.Industrial]);   // neutral look until a match starts
        RetroStyle.SetBiome(Levels.Industrial);
    }

    // ---------------------------------------------------------------- Biome colours

    Color wallColor;

    void ApplyBiome(Levels.Biome biome)
    {
        wallColor = biome.wall;
        if (floor != null) floor.color = biome.floor;
        foreach (var w in walls) if (w != null) w.color = biome.wall;
        if (Camera.main != null) Camera.main.backgroundColor = biome.outside;
    }

    // ---------------------------------------------------------------- Level building

    void Update()
    {
        if (square == null) return;
        var mm = MatchManager.Instance;

        if (mm == null)
        {
            if (levelRoot != null) ClearLevel();   // left the match
            return;
        }
        if (mm.LevelIndex.Value != builtLevel || levelRoot == null) BuildLevel(mm.LevelIndex.Value);

        // Scroll the chevrons on conveyor belts
        float t = Time.time;
        foreach (var b in beltVisuals)
        {
            bool horizontal = Mathf.Abs(b.dir.x) > Mathf.Abs(b.dir.y);
            float length = horizontal ? b.rect.z : b.rect.w;
            float sign = horizontal ? Mathf.Sign(b.dir.x) : Mathf.Sign(b.dir.y);
            int n = b.chevrons.Length;
            float spacing = length / n;                 // the chevrons exactly fill the belt, so the loop has no gap or overlap
            float half = length * 0.5f;
            for (int i = 0; i < n; i++)
            {
                if (b.chevrons[i] == null) continue;
                float along = Mathf.Repeat(i * spacing + t * LevelState.BeltSpeed * sign, length) - half;
                b.chevrons[i].position = horizontal
                    ? new Vector3(b.rect.x + along, b.rect.y, 0f)
                    : new Vector3(b.rect.x, b.rect.y + along, 0f);

                // Fade in at one end and out at the other so they never pop in or out
                float fade = Mathf.Clamp01((half - Mathf.Abs(along)) / 0.5f);
                var c = b.renderers[i].color; c.a = 0.55f * fade; b.renderers[i].color = c;
            }
        }
    }

    void ClearLevel()
    {
        if (levelRoot != null) Destroy(levelRoot.gameObject);
        levelRoot = null;
        builtLevel = -1;
        crates.Clear();
        beltVisuals.Clear();
        LevelState.Current = null;
    }

    void BuildLevel(int index)
    {
        ClearLevel();
        builtLevel = index;
        var level = Levels.Get(index);
        LevelState.Current = level;
        ApplyBiome(Levels.BiomeOf(level));
        RetroStyle.SetBiome(level.biome);

        levelRoot = new GameObject("Level").transform;
        levelRoot.SetParent(transform, false);

        // Solid obstacles
        foreach (var box in level.boxes)
        {
            var sr = Child(levelRoot, "Obstacle", wallColor, -3);
            sr.transform.position = new Vector3(box.x, box.y, 0f);
            sr.transform.localScale = new Vector3(box.z, box.w, 1f);
            sr.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one;
        }

        // Ice: slippery patches, lighter blue with white glints so they stand out from the snow
        foreach (var z in level.ice) BuildIce(z, Levels.BiomeOf(level).altFloor);

        // Desert: crates that bullets break
        for (int i = 0; i < level.crates.Length; i++)
            crates[i] = Crate.Create(levelRoot, square, i, level.crates[i]);

        // Industrial: conveyor belts
        foreach (var belt in level.belts) BuildBelt(belt);

        // Castle: a pair of portals
        if (level.portals.Length == 2)
        {
            var a = Portal.Create(levelRoot, level.portals[0], new Color(0.35f, 0.75f, 1f));
            var b = Portal.Create(levelRoot, level.portals[1], new Color(1f, 0.6f, 0.2f));
            a.other = b; b.other = a;
        }
    }

    void BuildIce(Vector4 z, Color color)
    {
        var root = new GameObject("Ice").transform;
        root.SetParent(levelRoot, false);
        Quad(root, new Vector2(z.x, z.y), new Vector2(z.z, z.w), color, -19);
        // Thin darker edge so the patch has a clear outline
        var edge = new Color(color.r * 0.7f, color.g * 0.8f, color.b * 0.95f);
        float t = 0.08f;
        Quad(root, new Vector2(z.x, z.y + z.w * 0.5f - t * 0.5f), new Vector2(z.z, t), edge, -18);
        Quad(root, new Vector2(z.x, z.y - z.w * 0.5f + t * 0.5f), new Vector2(z.z, t), edge, -18);
        Quad(root, new Vector2(z.x - z.z * 0.5f + t * 0.5f, z.y), new Vector2(t, z.w), edge, -18);
        Quad(root, new Vector2(z.x + z.z * 0.5f - t * 0.5f, z.y), new Vector2(t, z.w), edge, -18);

        // White glints, slanted, placed deterministically
        var rng = new System.Random((int)(z.x * 31 + z.y * 17 + z.z * 7));
        int glints = Mathf.Clamp(Mathf.RoundToInt(z.z * z.w / 6f), 3, 12);
        for (int i = 0; i < glints; i++)
        {
            var p = new Vector2(z.x + ((float)rng.NextDouble() - 0.5f) * (z.z - 1f), z.y + ((float)rng.NextDouble() - 0.5f) * (z.w - 1f));
            var q = Quad(root, p, new Vector2(0.5f + (float)rng.NextDouble() * 0.7f, 0.07f), Color.white, -18, 0.7f);
            q.transform.rotation = Quaternion.Euler(0, 0, 35f);
        }
    }

    void BuildBelt(Levels.Belt belt)
    {
        var r = belt.rect;
        var root = new GameObject("Belt").transform;
        root.SetParent(levelRoot, false);

        // Dark belt surface with a lighter edge on each side
        var surface = Quad(root, new Vector2(r.x, r.y), new Vector2(r.z, r.w), new Color(0.16f, 0.17f, 0.19f), -19);
        bool horizontal = Mathf.Abs(belt.dir.x) > Mathf.Abs(belt.dir.y);
        Vector2 edgeSize = horizontal ? new Vector2(r.z, 0.08f) : new Vector2(0.08f, r.w);
        Vector2 edgeOffset = horizontal ? new Vector2(0, r.w * 0.5f - 0.04f) : new Vector2(r.z * 0.5f - 0.04f, 0);
        var edgeColor = new Color(0.85f, 0.65f, 0.15f);
        Quad(root, new Vector2(r.x, r.y) + edgeOffset, edgeSize, edgeColor, -18);
        Quad(root, new Vector2(r.x, r.y) - edgeOffset, edgeSize, edgeColor, -18);

        // Chevrons that slide along the belt in its push direction
        float length = horizontal ? r.z : r.w;
        int count = Mathf.Max(2, Mathf.RoundToInt(length / 0.9f));
        var visual = new BeltVisual { rect = r, dir = belt.dir, chevrons = new Transform[count], renderers = new SpriteRenderer[count] };
        float angle = Mathf.Atan2(belt.dir.y, belt.dir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Chevron");
            go.transform.SetParent(root, false);
            go.transform.rotation = Quaternion.Euler(0, 0, angle);
            go.transform.localScale = Vector3.one * 0.45f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Fx.Triangle; sr.color = new Color(0.85f, 0.65f, 0.15f, 0.55f); sr.sortingOrder = -17;
            visual.chevrons[i] = go.transform;
            visual.renderers[i] = sr;
        }
        beltVisuals.Add(visual);
    }

    /// A crate was hit by a bullet (called on every client by MatchManager).
    public static void HitCrate(int id)
    {
        if (instance != null && instance.crates.TryGetValue(id, out var crate) && crate != null) crate.Hit();
    }

    // ---------------------------------------------------------------- Helpers

    SpriteRenderer Child(Transform parent, string name, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square; sr.color = color; sr.sortingOrder = order;
        return sr;
    }

    SpriteRenderer Quad(Transform parent, Vector2 pos, Vector2 size, Color color, int order, float alpha = 1f)
    {
        var sr = Child(parent, "Tile", new Color(color.r, color.g, color.b, alpha), order);
        sr.transform.position = pos;
        sr.transform.localScale = new Vector3(size.x, size.y, 1f);
        return sr;
    }
}
