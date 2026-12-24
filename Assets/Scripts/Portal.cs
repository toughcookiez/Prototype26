using System.Collections.Generic;
using UnityEngine;

/// One end of a Castle portal pair. Tanks and bullets that touch it come out of the other end, still moving the
/// same way. Each client builds its own portals and moves its own copies of bullets; a tank is only moved by its
/// owner (the position then syncs to everyone).
public class Portal : MonoBehaviour
{
    public Portal other;
    public const float Radius = 0.6f;
    const float Cooldown = 0.4f;

    static readonly Dictionary<int, float> lastUse = new Dictionary<int, float>();   // object id -> time it last teleported

    SpriteRenderer swirl, glow;
    float spin;

    public static Portal Create(Transform parent, Vector2 position, Color color)
    {
        var go = new GameObject("Portal");
        go.transform.SetParent(parent, false);
        go.transform.position = position;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = Radius;

        var p = go.AddComponent<Portal>();

        Part(go.transform, "Fill", Fx.Circle, 1.1f, new Color(color.r * 0.3f, color.g * 0.3f, color.b * 0.3f, 0.95f), -5);
        p.glow = Part(go.transform, "Glow", Fx.Circle, 1.9f, new Color(color.r, color.g, color.b, 0.2f), -6);
        p.swirl = Part(go.transform, "Ring", Fx.RingSprite, 1.4f, color, -4);
        Part(go.transform, "Ring2", Fx.RingSprite, 0.8f, new Color(1f, 1f, 1f, 0.7f), -4);
        return p;
    }

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, float scale, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite; sr.color = color; sr.sortingOrder = order;
        return sr;
    }

    void Update()
    {
        spin += Time.deltaTime;
        if (swirl != null) swirl.transform.localScale = Vector3.one * (1.4f + 0.08f * Mathf.Sin(spin * 5f));
        if (glow != null) glow.transform.localScale = Vector3.one * (1.9f + 0.2f * Mathf.Sin(spin * 3f + 1f));
    }

    void OnTriggerEnter2D(Collider2D c) => Enter(c);
    void OnTriggerStay2D(Collider2D c) => Enter(c);

    void Enter(Collider2D c)
    {
        if (other == null) return;

        var bullet = c.GetComponent<Bullet>();
        if (bullet != null)
        {
            if (!Ready(bullet.GetInstanceID())) return;
            Vector2 dir = bullet.Direction;
            if (dir == Vector2.zero) return;
            Use(bullet.GetInstanceID());
            bullet.Teleport(other.Exit(dir));
            Sfx.Teleport();
            Flash();
            return;
        }

        var tank = c.GetComponentInParent<TankController>();
        if (tank != null && tank.IsSpawned && tank.IsOwner)
        {
            var hp = tank.GetComponent<TankHealth>();
            if (hp != null && !hp.IsAlive) return;
            int key = tank.GetInstanceID();
            if (!Ready(key)) return;
            Vector2 dir = tank.TravelDirection;
            Use(key);
            tank.PortalTeleport(other.Exit(dir));
            Flash();
        }
    }

    /// Where something moving in `dir` comes out of this portal.
    Vector2 Exit(Vector2 dir) => (Vector2)transform.position + dir.normalized * (Radius + 0.45f);

    static bool Ready(int key) => !lastUse.TryGetValue(key, out float t) || Time.time - t > Cooldown;
    void Use(int key) { lastUse[key] = Time.time; other.PulseFx(); }

    void Flash() => Fx.Ring(transform.position, 0.9f, swirl != null ? swirl.color : Color.white, 0.25f);
    void PulseFx() => Fx.Ring(transform.position, 0.9f, swirl != null ? swirl.color : Color.white, 0.25f);
}
