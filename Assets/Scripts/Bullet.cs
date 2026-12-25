using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// Straight-flying bullet. Every client spawns its own copy (via RPC); only the server's copy applies damage.
/// Optional card effects: wall bounces, piercing through tanks, and homing toward the enemy.
public class Bullet : MonoBehaviour
{
    GameObject owner;
    float damage;
    int bouncesLeft, pierceLeft;
    // Homing only works on enemies inside a vision cone in front of the bullet (half-angle, in degrees)
    const float HomingCone = 40f;
    float lifeLeft, size, fizzleTime;
    bool dying;     // true once the bullet is vanishing (it no longer hits anything)
    bool bounced;   // once a bullet has ricocheted it can hit its own shooter
    int bounceCount;
    bool resolved;  // server: the shot has been reported as a hit or a miss (Sharpshooter)
    TankHealth[] tankCache; float tankCacheTime;   // server: for the Close Call check
    TankHealth closeTank; float closeDist; bool closeAwarded;
    const float CloseCallRange = 1.3f;
    float homingRate, retargetTimer;
    Rigidbody2D rb;
    TankHealth target;
    readonly HashSet<TankHealth> alreadyHit = new HashSet<TankHealth>();

    public static Bullet Spawn(Vector2 position, Vector2 direction, float speed, float lifetime, GameObject owner, float damage,
        float size = 0.25f, int bounces = 0, int pierce = 0, float homing = 0f)
    {
        var go = new GameObject("Bullet");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * size;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Fx.Circle;
        sr.color = new Color(1f, 0.85f, 0.2f);
        sr.sortingOrder = 4;

        // Looks: soft glow halo behind, hot white core in front, and a tapering trail
        // Plain bullets stay modest; the flashy bits only show up on charged (bigger) shots
        float power = Mathf.Clamp01((size - 0.25f) / 0.25f);
        SpriteRenderer glow = null, outer = null, core = null;
        if (power > 0f)
        {
            Color hot = Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.35f, 0.15f), power);   // yellow -> red-orange
            sr.color = hot;
            outer = AddPart(go.transform, "Aura", 3.2f, new Color(hot.r, hot.g, hot.b, 0.12f * power), 2);
            glow = AddPart(go.transform, "Glow", 2f, new Color(hot.r, hot.g, hot.b, 0.3f * power), 3);
            core = AddPart(go.transform, "Core", 0.6f, new Color(1f, 1f, 0.9f), 5);

            // Big muzzle flash: shockwave ring plus a spray of squares
            Fx.Ring(position, 0.9f * power + 0.3f, hot, 0.2f);
            Fx.Burst(position, 3 + Mathf.RoundToInt(9 * power), new Color(1f, 0.9f, 0.5f), 5f, 0.5f + 0.5f * power);
            CameraShake.Shake(0.04f * power, 0.1f);
        }
        TrailRenderer trail = null;
        if (power > 0f) trail = BuildTrail(go.transform, size, power);
        else
        {
            // Regular bullet: a little pill-shaped shell with a pale highlight, trailing a dotted line of small squares
            sr.enabled = false;
            var body = AddPart(go.transform, "Body", 1f, new Color(1f, 0.8f, 0.15f), 4);
            body.transform.localScale = new Vector3(1.7f, 0.85f, 1f);
            var shine = AddPart(go.transform, "Shine", 1f, new Color(1f, 0.97f, 0.7f), 5);
            shine.transform.localScale = new Vector3(0.9f, 0.4f, 1f);
            shine.transform.localPosition = new Vector3(0.12f, 0.05f, 0f);
        }

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;   // so kinematic (remote) tanks still register hits
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.linearVelocity = direction.normalized * speed;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        var b = go.AddComponent<Bullet>();
        b.rb = rb;
        b.owner = owner;
        b.damage = damage;
        b.bouncesLeft = bounces;
        b.pierceLeft = pierce;
        b.homingRate = homing;
        b.lifeLeft = lifetime;
        b.size = size;
        b.trail = trail;
        b.power = power;
        b.glow = glow; b.outer = outer; b.core = core;
        return b;
    }

    TrailRenderer trail;
    static Material trailMat;

    /// Used by portals: the way the bullet is currently travelling, and a jump to a new position.
    public Vector2 Direction => rb != null ? rb.linearVelocity.normalized : Vector2.zero;
    public void Teleport(Vector2 position)
    {
        rb.position = position;
        transform.position = position;
        if (trail != null) trail.Clear();
    }
    float power, sparkTimer;
    SpriteRenderer glow, outer, core;

    /// Charged shots throb and shed sparks as they fly.
    void Charged()
    {
        float t = Time.time * 22f + GetInstanceID();
        if (glow != null) glow.transform.localScale = Vector3.one * (2f + 0.35f * Mathf.Sin(t));
        if (outer != null) outer.transform.localScale = Vector3.one * (3.2f + 0.6f * Mathf.Sin(t * 0.7f + 1f));
        if (core != null) core.transform.localScale = Vector3.one * (0.6f + 0.08f * Mathf.Sin(t * 1.3f));

        sparkTimer -= Time.deltaTime;
        if (sparkTimer <= 0f)
        {
            sparkTimer = 0.035f;
            Vector2 jitter = Random.insideUnitCircle * size * 0.4f;
            Fx.Burst((Vector2)transform.position + jitter, 1, new Color(1f, 0.75f, 0.25f), 1.2f, 0.35f);
        }
    }

    static SpriteRenderer AddPart(Transform parent, string name, float scale, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Fx.Circle; sr.color = color; sr.sortingOrder = order;
        return sr;
    }

    static TrailRenderer BuildTrail(Transform parent, float size, float power)
    {
        var go = new GameObject("Trail");
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TrailRenderer>();
        if (trailMat == null) trailMat = new Material(Shader.Find("Sprites/Default"));
        t.sharedMaterial = trailMat;
        t.time = Mathf.Lerp(0.07f, 0.3f, power);                        // short, subtle tail on plain bullets
        t.minVertexDistance = 0.05f;
        t.widthMultiplier = size * Mathf.Lerp(0.55f, 1.1f, power);                                 // world units, tapers to a point
        t.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.1f), 1f) },
            new[] { new GradientAlphaKey(Mathf.Lerp(0.4f, 0.85f, power), 0f), new GradientAlphaKey(0f, 1f) });
        t.colorGradient = g;
        t.numCapVertices = 4;
        t.sortingOrder = 3;
        return t;
    }

    /// Detach the trail so it fades out on its own instead of vanishing with the bullet.
    void ReleaseTrail()
    {
        if (trail == null) return;
        trail.transform.SetParent(null, true);
        trail.emitting = false;
        Destroy(trail.gameObject, trail.time + 0.05f);
        trail = null;
    }

    void Update()
    {
        if (dying)
        {
            // Fizzle: shrink to nothing quickly
            fizzleTime += Time.deltaTime;
            float k = fizzleTime / 0.12f;
            if (k >= 1f) { Destroy(gameObject); return; }
            transform.localScale = Vector3.one * size * (1f - k);
            return;
        }

        lifeLeft -= Time.deltaTime;
        if (lifeLeft <= 0f) { Fizzle(); return; }
        if (homingRate > 0f) Home();
        CheckCloseCall();

        // Face the way we're flying (the regular bullet is a stretched shell)
        Vector2 v = rb.linearVelocity;
        if (v.sqrMagnitude > 0.01f) transform.right = v;

        if (power > 0f) Charged();
        else
        {
            sparkTimer -= Time.deltaTime;
            if (sparkTimer <= 0f)
            {
                sparkTimer = 0.045f;
                Fx.Burst((Vector2)transform.position - v.normalized * size * 0.6f, 1, new Color(1f, 0.85f, 0.3f, 0.7f), 0.3f, 0.22f);
            }
        }
    }

    /// Ran out of time: the bullet quietly shrinks away.
    void Fizzle()
    {
        Resolve(false);
        dying = true;
        ReleaseTrail();
        rb.linearVelocity = Vector2.zero;
        GetComponent<Collider2D>().enabled = false;
    }

    /// Hit something: a little burst of yellow squares, then gone.
    void Pop()
    {
        if (dying) return;
        Resolve(false);   // (does nothing if this bullet already hit a tank)
        Fx.Burst(transform.position, 7, new Color(1f, 0.85f, 0.2f), 3.5f, Mathf.Max(0.4f, size / 0.25f * 0.45f));
        ReleaseTrail();
        Destroy(gameObject);
    }

    // ---- Achievements (server's copy of the bullet only) ----

    /// The client id of whoever fired this bullet (ulong.MaxValue if unknown).
    ulong ShooterId => owner != null && owner.TryGetComponent(out NetworkObject no) ? no.OwnerClientId : ulong.MaxValue;

    /// The bullet is finished: tell the achievements whether it hit the opponent (only the first call counts).
    void Resolve(bool hitOpponent)
    {
        if (resolved) return;
        resolved = true;
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsServer) Achievements.ServerShotResult(ShooterId, hitOpponent);
    }

    /// Close Call: the bullet came toward a dashing tank, got within CloseCallRange and flew past without hitting it.
    void CheckCloseCall()
    {
        var nm = NetworkManager.Singleton;
        if (closeAwarded || nm == null || !nm.IsServer) return;

        if (tankCache == null || Time.time - tankCacheTime > 0.5f)
        {
            tankCache = FindObjectsByType<TankHealth>(FindObjectsSortMode.None);
            tankCacheTime = Time.time;
        }

        foreach (var t in tankCache)
        {
            if (t == null || !t.IsAlive || alreadyHit.Contains(t) || (t.gameObject == owner && !bounced)) continue;
            Vector2 to = (Vector2)t.transform.position - rb.position;
            float d = to.magnitude;

            if (closeTank == null)
            {
                if (d < CloseCallRange && t.TryGetComponent(out TankController tc) && tc.IsDashingNow && Vector2.Dot(rb.linearVelocity, to) > 0f) { closeTank = t; closeDist = d; }
            }
            else if (closeTank == t)
            {
                if (d < closeDist) closeDist = d;
                else if (d > closeDist + 0.05f)   // it has passed its closest point without hitting
                {
                    closeAwarded = true;
                    Achievements.ServerCloseCall(t.OwnerClientId);
                    return;
                }
            }
        }
    }

    void Home()
    {
        retargetTimer -= Time.deltaTime;
        if (retargetTimer <= 0f || target == null || !target.IsAlive)
        {
            retargetTimer = 0.25f;
            target = null;
            float best = float.MaxValue;
            foreach (var t in FindObjectsByType<TankHealth>(FindObjectsSortMode.None))
            {
                if (t.gameObject == owner || !t.IsAlive || alreadyHit.Contains(t)) continue;
                Vector2 to = (Vector2)t.transform.position - rb.position;
                if (Vector2.Angle(rb.linearVelocity, to) > HomingCone) continue;   // outside the vision cone
                float d = to.sqrMagnitude;
                if (d < best) { best = d; target = t; }
            }
        }
        if (target == null) return;

        // Lose the target the moment it leaves the cone, not just at the next re-scan
        if (Vector2.Angle(rb.linearVelocity, (Vector2)target.transform.position - rb.position) > HomingCone) { target = null; return; }

        Vector2 vel = rb.linearVelocity;
        Vector2 want = (Vector2)target.transform.position - rb.position;
        float angle = Vector2.SignedAngle(vel, want);
        float turn = Mathf.Clamp(angle, -homingRate * Time.deltaTime, homingRate * Time.deltaTime);
        rb.linearVelocity = Quaternion.Euler(0, 0, turn) * vel;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (dying || other.isTrigger) return;

        var hp = other.GetComponentInParent<TankHealth>();
        if (hp != null)
        {
            if ((hp.gameObject == owner && !bounced) || !hp.IsAlive) return;
            if (!alreadyHit.Add(hp)) return;     // a piercing bullet only hits each tank once
            if (power > 0f) Sfx.Explosion(0.7f + 0.3f * power);   // charged shots go bang on a tank too
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsServer)
            {
                Resolve(hp.gameObject != owner);   // report the hit before the damage, which may end the match
                hp.ServerTakeDamage(damage, new HitInfo
                {
                    attacker = ShooterId, source = HitSource.Bullet, bounces = bounceCount, fullCharge = power >= 0.99f,
                });
            }
            if (pierceLeft > 0) { pierceLeft--; return; }
            Pop();
            return;
        }

        // Crates (Desert): the server's copy of the bullet tells everyone to damage the crate
        if (other.TryGetComponent(out Crate crate))
        {
            var nm2 = NetworkManager.Singleton;
            if (nm2 != null && nm2.IsServer && MatchManager.Instance != null) MatchManager.Instance.ServerHitCrate(crate.id);
        }

        // Wall
        if (power > 0f)
        {
            ChargedImpact(other, bouncesLeft <= 0);
            Sfx.Explosion(bouncesLeft <= 0 ? 1f : 0.6f);   // a bounce is a smaller bang
        }
        if (bouncesLeft > 0) { Sfx.Bounce(); Bounce(other); return; }
        Sfx.HitWall();
        Pop();
    }

    /// A charged shot hit a wall: flash, shockwave, sparks, shake and a scorch mark (smaller if it is about to bounce).
    void ChargedImpact(Collider2D wall, bool finalHit)
    {
        Vector2 dir = rb.linearVelocity.sqrMagnitude > 0.0001f ? rb.linearVelocity.normalized : Vector2.right;
        Vector2 normal = -dir, point = rb.position;

        // Triggers give no contact normal, so cast back at the wall we just entered to find it
        foreach (var h in Physics2D.RaycastAll(rb.position - dir * 0.6f, dir, 1.2f))
            if (h.collider == wall) { normal = h.normal; point = h.point; break; }

        Color hot = Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.35f, 0.15f), power);   // same colour as the bullet
        ImpactFx.ChargedWallHit(point, normal, power, hot, finalHit);
    }

    void Bounce(Collider2D wall)
    {
        Vector2 vel = rb.linearVelocity;
        Vector2 dir = vel.normalized;
        Vector2 normal = -dir, point = rb.position;

        // Triggers give no contact normal, so cast back at the wall we just entered to find it
        foreach (var h in Physics2D.RaycastAll(rb.position - dir * 0.6f, dir, 1.2f))
            if (h.collider == wall) { normal = h.normal; point = h.point; break; }

        Vector2 pos = point + normal * 0.2f;
        rb.position = pos;
        transform.position = pos;
        rb.linearVelocity = Vector2.Reflect(vel, normal);
        bouncesLeft--;
        bounceCount++;
        bounced = true;
    }
}
