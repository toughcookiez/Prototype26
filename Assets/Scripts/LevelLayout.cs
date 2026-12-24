using UnityEngine;

public enum BiomeId { Industrial, Desert, Ice, Castle }

/// Root of a level prefab (Assets/Resources/Levels). Every prefab in that folder is a level in the game; add a new one
/// (duplicate an existing prefab) and it shows up automatically. Keep the prefab root at position 0,0 with scale 1.
///
/// Build the level out of the child objects below. Position and scale are the box centre and size, in world units.
/// The playable area is x -9..9, y -5.5..5.5. The two player spawn points are set on this component (defaults (-7,-3.5) for the host and (7,3.5) for the other player), so keep them clear.
/// Keep layouts symmetric so neither side has an advantage. Rotation is ignored. Disable a child to remove it.
///   LevelWall    solid obstacle
///   LevelCrate   destructible crate (Desert). Crates are numbered by their order in the hierarchy
///   LevelBelt    conveyor belt (Industrial). Pushes tanks in "direction"
///   LevelIce     slippery patch (Ice)
///   LevelPortal  exactly two of these make a portal pair (Castle)
public class LevelLayout : MonoBehaviour
{
    public string displayName = "New Level";
    public BiomeId biome;
    [Tooltip("Position in the level list inside its biome (lower = earlier)")]
    public int order;

    [Header("Where the players start")]
    public Vector2 hostSpawn = new Vector2(-7f, -3.5f);
    public Vector2 clientSpawn = new Vector2(7f, 3.5f);

    public string LevelName => string.IsNullOrEmpty(displayName) ? name : displayName;

    void OnDrawGizmos()
    {
        // Biome floor and the playable area, so the layout reads like the real arena
        var b = Levels.Biomes[(int)biome];
        var f = b.floor; f.a = 0.35f;
        Gizmos.color = f;
        Gizmos.DrawCube(Vector3.zero, new Vector3(18f, 11f, 0.01f));
        Gizmos.color = new Color(1f, 1f, 1f, 0.5f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(18f, 11f, 0.01f));

        // The two spawn points: host in green, the other player in magenta
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.9f);
        Gizmos.DrawWireSphere(hostSpawn, 0.5f);
        Gizmos.DrawSphere(hostSpawn, 0.15f);
        Gizmos.color = new Color(1f, 0.35f, 0.9f, 0.9f);
        Gizmos.DrawWireSphere(clientSpawn, 0.5f);
        Gizmos.DrawSphere(clientSpawn, 0.15f);
    }
}

/// Shared look for the boxes drawn in the editor.
public abstract class LevelPart : MonoBehaviour
{
    protected abstract Color GizmoColor { get; }

    void OnDrawGizmos()
    {
        var s = transform.lossyScale;
        var p = transform.position;
        var c = GizmoColor;
        Gizmos.color = new Color(c.r, c.g, c.b, 0.65f);
        Gizmos.DrawCube(p, new Vector3(s.x, s.y, 0.01f));
        Gizmos.color = c;
        Gizmos.DrawWireCube(p, new Vector3(s.x, s.y, 0.01f));
        DrawExtra(p, s);
    }

    protected virtual void DrawExtra(Vector3 p, Vector3 s) { }
}
