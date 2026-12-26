using UnityEngine;

/// A destructible box (Desert biome). Every client builds the same crates with the same ids; when the server's
/// bullet hits one, MatchManager tells everyone to damage that id, so they all lose it at the same moment.
public class Crate : MonoBehaviour
{
    public int id;
    public int maxHealth = 3;
    int health;
    SpriteRenderer inner;
    Color innerColor;
    float flash;
    static readonly Color Wood = new Color(0.62f, 0.42f, 0.20f);

    public static Crate Create(Transform parent, Sprite square, int id, Vector4 box)
    {
        var go = new GameObject("Crate");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(box.x, box.y, 0f);
        go.transform.localScale = new Vector3(box.z, box.w, 1f);

        var frame = go.AddComponent<SpriteRenderer>();
        frame.sprite = square; frame.color = new Color(0.38f, 0.24f, 0.11f); frame.sortingOrder = -3;
        go.AddComponent<BoxCollider2D>().size = Vector2.one;

        var panel = new GameObject("Panel");
        panel.transform.SetParent(go.transform, false);
        panel.transform.localScale = Vector3.one * 0.78f;
        var inner = panel.AddComponent<SpriteRenderer>();
        inner.sprite = square; inner.color = Wood; inner.sortingOrder = -2;

        var c = go.AddComponent<Crate>();
        c.id = id; c.health = c.maxHealth; c.inner = inner; c.innerColor = Wood;
        return c;
    }

    /// One bullet hit. Runs on every client.
    public void Hit()
    {
        health--;
        if (health > 0) Sfx.BoxHit();
        if (health <= 0)
        {
            Sfx.BoxBreak();
            Fx.Burst(transform.position, 14, Wood, 5f, 1f);
            CameraShake.Shake(0.05f, 0.1f);
            Destroy(gameObject);
            return;
        }

        Fx.Burst(transform.position, 5, Wood, 3f, 0.6f);
        flash = 0.08f;   // quick white flash on each hit (the colour itself stays the same)
    }

    void Update()
    {
        if (inner == null) return;
        if (flash > 0f) { flash -= Time.deltaTime; inner.color = Color.white; }
        else inner.color = innerColor;
    }
}
