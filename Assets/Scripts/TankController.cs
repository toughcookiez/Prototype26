using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// WASD moves the tank, Left Shift dashes. Only the owning player reads input; the hull angle is synced to everyone else.
[RequireComponent(typeof(Rigidbody2D))]
public class TankController : NetworkBehaviour
{
    [SerializeField] float moveSpeed = 3f;
    [SerializeField] float acceleration = 40f;
    [SerializeField] float hullTurnSpeed = 200f;   // degrees per second
    [Tooltip("If true, the tank can drive in reverse (hull never turns more than 90 degrees to face the new direction). If false, the same end always leads.")]
    [SerializeField] bool allowReverse = false;

    [Header("Dash (Left Shift)")]
    [SerializeField] float dashSpeed = 11f;
    [SerializeField] float dashDuration = 0.18f;   // dash distance = speed x duration
    [SerializeField] float dashCooldown = 1.5f;

    [Header("Battering Ram card")]
    [SerializeField] float ramRadius = 1.4f;      // how close to an enemy counts as hitting it
    [SerializeField] float ramKnockback = 30f;     // speed the enemy is shoved away at
    [SerializeField] float ramDamage = 0.5f;       // damage per ram hit (0 = knockback only)

    [Header("Dash dust")]
    [SerializeField] float dustRate = 40f;           // puffs per second per tread while dashing
    [SerializeField] float dustSize = 0.22f;
    [SerializeField] float dustLifetime = 0.4f;
    [SerializeField, Range(0f, 1f)] float dustAlpha = 1f;
    [SerializeField] Color dustColor = Color.white;

    [Tooltip("Visual hull (turns with movement). The turret is a separate child that always follows the mouse.")]
    [SerializeField] Transform hull;
    [Tooltip("Sprites tinted with this player's colour.")]
    [SerializeField] SpriteRenderer[] tintRenderers;

    Vector2 lastFlamePos;

    // Fire Trail card: the owner asks the server, which checks the card and tells everyone to light a patch
    [Rpc(SendTo.Server)]
    void FlameRequestRpc(Vector2 position)
    {
        if (TryGetComponent(out TankUpgrades up) && up.Stats.dashFire) FlameRpc(position, OwnerClientId);
    }

    [Rpc(SendTo.Everyone)]
    void FlameRpc(Vector2 position, ulong ownerId) => FlamePatch.Create(position, ownerId);

    /// True while this tank is mid-dash (known on every client; the server reads the owner's synced value).
    public bool IsDashingNow => IsSpawned && (IsOwner ? Dashing : isDashing.Value);

    public static Color ColorFor(ulong clientId) => Palette[(int)(clientId % (ulong)Palette.Length)];

    static readonly Color[] Palette =
    {
        new Color(0.25f, 0.6f, 0.3f), new Color(0.85f, 0.35f, 0.3f),
        new Color(0.3f, 0.5f, 0.9f),  new Color(0.9f, 0.75f, 0.25f),
    };

    readonly NetworkVariable<float> hullAngle = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    Rigidbody2D rb;
    TankHealth health;
    TankUpgrades upgrades;
    TankStats Stats => upgrades != null ? upgrades.Stats : DefaultStats;
    static readonly TankStats DefaultStats = new TankStats();
    Vector2 input;
    Vector2 dashDir;
    float dashEndTime, nextDashTime;
    bool wasDashing;
    readonly System.Collections.Generic.List<ParticleSystem> dust = new System.Collections.Generic.List<ParticleSystem>();
    readonly System.Collections.Generic.List<int> dustSides = new System.Collections.Generic.List<int>();
    Vector2 lastPos, moveDir = Vector2.right;
    static Texture2D softCircle;
    readonly NetworkVariable<bool> isDashing = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    bool Dashing => Time.time < dashEndTime;
    readonly System.Collections.Generic.List<TankHealth> ramHits = new System.Collections.Generic.List<TankHealth>();
    Vector2 knockVel;
    float knockEnd;
    const float KnockTime = 0.4f;
    SpriteRenderer ramWedge;
    float ramAmount;   // 0 = hidden, 1 = fully out
    readonly NetworkVariable<bool> isKnocked = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<TankHealth>();
        upgrades = GetComponent<TankUpgrades>();
        if (GetComponent<DashShieldFx>() == null) gameObject.AddComponent<DashShieldFx>();   // the bubble shown by the Dash Shield card
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.linearDamping = 0f;
    }

    public override void OnNetworkSpawn()
    {
        // Only the owner simulates physics; everyone else is moved by NetworkTransform.
        rb.bodyType = IsOwner ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;

        var c = Palette[(int)(OwnerClientId % (ulong)Palette.Length)];
        BuildDust();
        if (tintRenderers != null)
            for (int i = 0; i < tintRenderers.Length; i++)
            {
                if (tintRenderers[i] == null) continue;
                // Hull (first entry) gets the player colour; the turret base is ~24% brighter, the same ratio as in the prefab.
                var shade = i == 0 ? c : new Color(Mathf.Min(1f, c.r * 1.24f), Mathf.Min(1f, c.g * 1.24f), Mathf.Min(1f, c.b * 1.24f), 1f);
                tintRenderers[i].color = shade;
            }

        // Barrel and treads are darker shades of the player colour (found by name so the prefab needn't change).
        foreach (var r in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r.name == "Barrel") r.color = new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f, 1f);
            else if (r.name.StartsWith("Tread")) r.color = new Color(c.r * 0.45f, c.g * 0.45f, c.b * 0.45f, 1f);
        }
    }

    void Update()
    {
        if (!IsSpawned || hull == null) return;

        UpdateDashTrail();   // runs on every client, so everyone sees the dash

        if (!IsOwner)
        {
            hull.rotation = Quaternion.Euler(0, 0, Mathf.MoveTowardsAngle(hull.eulerAngles.z, hullAngle.Value, 1080f * Time.deltaTime));
            return;
        }

        input = Vector2.zero;
        var kb = Keyboard.current;
        bool alive = (health == null || health.IsAlive) && !MainMenuUI.ScreenOpen;   // no driving while the lobby or game over screen is up
        if (kb != null && alive)
        {
            if (kb.wKey.isPressed) input.y += 1;
            if (kb.sKey.isPressed) input.y -= 1;
            if (kb.dKey.isPressed) input.x += 1;
            if (kb.aKey.isPressed) input.x -= 1;
        }
        input = Vector2.ClampMagnitude(input, 1f);

        // Dash: burst in the input direction (or the way the hull is facing if no keys are held)
        if (kb != null && alive && kb.leftShiftKey.wasPressedThisFrame && !Dashing && Time.time >= nextDashTime)
        {
            dashDir = input != Vector2.zero ? input.normalized : (Vector2)hull.right;
            dashEndTime = Time.time + dashDuration * Stats.dashDurationMult;
            ramHits.Clear();
            nextDashTime = Time.time + dashCooldown * Stats.dashCooldownMult;

            // Mines card: every dash leaves a mine where it started
            if (Stats.maxMines > 0 && TryGetComponent(out TankMines mines)) mines.DropMine(transform.position);

            // Fire Trail card: the dash starts a line of flames
            if (Stats.dashFire) { FlameRequestRpc(transform.position); lastFlamePos = transform.position; }
        }

        // Fire Trail card: another patch of fire every half unit travelled
        if (Dashing && Stats.dashFire && Vector2.Distance(rb.position, lastFlamePos) >= 0.5f)
        {
            lastFlamePos = rb.position;
            FlameRequestRpc(rb.position);
        }

        // Battering Ram card: enemies the dash runs into get knocked back
        if (Dashing && Stats.dashRam) CheckRam();

        if (input != Vector2.zero)
        {
            float target = Mathf.Atan2(input.y, input.x) * Mathf.Rad2Deg;
            float current = hull.eulerAngles.z;
            if (allowReverse && Mathf.Abs(Mathf.DeltaAngle(current, target)) > 90f) target += 180f;
            float angle = Mathf.MoveTowardsAngle(current, target, hullTurnSpeed * Stats.hullTurnMult * Time.deltaTime);
            hull.rotation = Quaternion.Euler(0, 0, angle);
            if (Mathf.Abs(Mathf.DeltaAngle(angle, hullAngle.Value)) > 0.5f) hullAngle.Value = angle;
        }
    }

    // Dash kicks up dust from the rear of each tread. The owner publishes its dash state so every client draws it.
    void UpdateDashTrail()
    {
        bool dashing = IsOwner ? Dashing : isDashing.Value;
        if (IsOwner && isDashing.Value != dashing) isDashing.Value = dashing;
        if (IsOwner && isKnocked.Value && Time.time >= knockEnd) isKnocked.Value = false;
        bool alive = health == null || health.IsAlive;
        if (dashing && !wasDashing && alive) Sfx.Dash();   // every client hears the dash start
        wasDashing = dashing;
        bool emit = (dashing || isKnocked.Value) && alive;   // being knocked back also kicks up dust

        // Direction of travel: the owner knows it exactly; remote clients infer it from movement.
        Vector2 pos = transform.position;
        if (IsOwner && Dashing) moveDir = dashDir;
        else if ((pos - lastPos).sqrMagnitude > 0.0001f) moveDir = (pos - lastPos).normalized;
        lastPos = pos;

        // Battering Ram card: a white spike on the front of the tank while dashing
        bool ram = dashing && alive && Stats.dashRam;
        if (ram && ramWedge == null)
        {
            var go = new GameObject("Ram Wedge");
            go.transform.SetParent(transform, false);
            ramWedge = go.AddComponent<SpriteRenderer>();
            ramWedge.sprite = Fx.Triangle;
            ramWedge.color = Color.white;
            ramWedge.sortingOrder = 9;
            go.transform.localScale = new Vector3(0.7f, 0.9f, 1f);
        }
        // Ease in and out: the spike slides out of the tank and grows, then retracts when the dash ends
        ramAmount = Mathf.MoveTowards(ramAmount, ram ? 1f : 0f, Time.deltaTime / (ram ? 0.06f : 0.16f));   // quick out, slightly slower back in
        if (ramWedge != null)
        {
            ramWedge.enabled = ramAmount > 0.01f;
            if (ramWedge.enabled)
            {
                float e = ramAmount * ramAmount * (3f - 2f * ramAmount);   // smoothstep
                ramWedge.transform.position = pos + moveDir * Mathf.Lerp(0.4f, 0.85f, e);
                ramWedge.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg);
                ramWedge.transform.localScale = new Vector3(0.7f * e, 0.9f * Mathf.Lerp(0.5f, 1f, e), 1f);
                ramWedge.color = new Color(1f, 1f, 1f, e);
            }
        }

        // Dust comes out of the back of each tread, i.e. opposite the direction of travel
        Vector2 perp = new Vector2(-moveDir.y, moveDir.x);
        for (int i = 0; i < dust.Count; i++)
        {
            var ps = dust[i];
            if (ps == null) continue;
            ps.transform.position = pos - moveDir * 0.5f + perp * (dustSides[i] * 0.5f);
            var em = ps.emission;
            em.enabled = emit;
        }
    }

    void BuildDust()
    {
        // One emitter per side; they are repositioned every frame behind the tank relative to its travel direction.
        for (int side = -1; side <= 1; side += 2)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(transform, false);
            dustSides.Add(side);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;   // puffs stay where they were kicked up
            main.startLifetime = new ParticleSystem.MinMaxCurve(dustLifetime * 0.6f, dustLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(dustSize * 0.6f, dustSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 0.5f);
            main.maxParticles = 200;
            main.startColor = new Color(dustColor.r, dustColor.g, dustColor.b, dustAlpha);

            var em = ps.emission;
            em.rateOverTime = dustRate;
            em.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;   // puffs scatter in all directions in 2D
            shape.radius = 0.05f;

            // Cartoon style: solid white squares that stay opaque and shrink away to nothing
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f)));

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.mainTexture = GetSquare();
            psr.sharedMaterial = mat;
            psr.sortingOrder = -1;   // under the tank

            ps.Play();
            dust.Add(ps);
        }
    }

    public static Texture2D GetSquare()
    {
        if (softCircle != null) return softCircle;
        softCircle = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = Color.white;
        softCircle.SetPixels(px);
        softCircle.Apply();
        return softCircle;
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsOwner) return;
        if (Time.time < knockEnd) { rb.linearVelocity = knockVel * ((knockEnd - Time.time) / KnockTime); return; }   // knocked back by a ram
        if (Dashing) { rb.linearVelocity = dashDir * dashSpeed; return; }
        // Level mechanics: conveyor belts carry the tank, ice makes it slide
        Vector2 target = input * moveSpeed * Stats.moveSpeedMult + LevelState.BeltAt(rb.position);
        float accel = acceleration * (LevelState.Slippery(rb.position) ? 0.12f : 1f);
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, target, accel * Time.fixedDeltaTime);
    }

    // ---- Portals (Castle) ----
    public Vector2 TravelDirection
    {
        get
        {
            Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
            return v.sqrMagnitude > 0.1f ? v.normalized : (Vector2)hull.right;
        }
    }

    /// Jump to a new position (the owner moves the tank, so this only runs on the owner).
    public void PortalTeleport(Vector2 position)
    {
        rb.position = position;
        transform.position = position;
        var nt = GetComponent<Unity.Netcode.Components.NetworkTransform>();
        if (nt != null && IsSpawned) nt.Teleport(position, Quaternion.identity, transform.localScale);
        Fx.Ring(position, 0.9f, Color.white, 0.25f);
        CameraShake.Shake(0.04f, 0.1f);
        Sfx.Teleport();
        TeleportSoundRpc();   // the opponent hears it too
    }

    [Rpc(SendTo.NotMe)]
    void TeleportSoundRpc() => Sfx.Teleport();

    // Ramming into a wall ends the dash on the spot
    void OnCollisionEnter2D(Collision2D col) => StopDashOnWall(col);
    void OnCollisionStay2D(Collision2D col) => StopDashOnWall(col);

    void StopDashOnWall(Collision2D col)
    {
        if (!IsSpawned || !IsOwner || !Dashing || !Stats.dashRam) return;
        if (col.collider.GetComponentInParent<TankHealth>() != null) return;   // only walls, not other tanks
        if (Vector2.Dot(col.GetContact(0).normal, dashDir) > -0.3f) return;     // ignore grazing a wall we're sliding along
        dashEndTime = Time.time;
        rb.linearVelocity = Vector2.zero;
        CameraShake.Shake(0.08f, 0.12f);
    }

    // ---- Battering Ram ----
    // The dashing player's own client spots the collision, since it is the one moving the tank.
    void CheckRam()
    {
        foreach (var c in Physics2D.OverlapCircleAll(transform.position, ramRadius))
        {
            var hp = c.GetComponentInParent<TankHealth>();
            if (hp == null || hp.gameObject == gameObject || !hp.IsAlive || ramHits.Contains(hp)) continue;
            ramHits.Add(hp);   // each enemy is hit once per dash
            RamRpc(hp.NetworkObjectId, dashDir);
        }
    }

    [Rpc(SendTo.Server)]
    void RamRpc(ulong victimId, Vector2 direction)
    {
        if (!Stats.dashRam || (health != null && !health.IsAlive)) return;
        if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(victimId, out var victim)) return;
        if (victim.gameObject == gameObject || !victim.TryGetComponent(out TankHealth hp) || !hp.IsAlive) return;
        if (Vector2.Distance(victim.transform.position, transform.position) > ramRadius * 3f) return;   // sanity check against lag/cheating

        if (ramDamage > 0f) hp.ServerTakeDamage(ramDamage);
        if (victim.TryGetComponent(out TankController other)) other.KnockbackRpc(direction.normalized * ramKnockback);
        RamImpactRpc(victim.transform.position, victimId);
    }

    // Impact: white burst at the hit, flash and sparks on the victim, and a solid screen shake
    [Rpc(SendTo.Everyone)]
    void RamImpactRpc(Vector2 position, ulong victimId)
    {
        Fx.Burst(position, 20, Color.white, 9f);
        if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(victimId, out var v) && v.TryGetComponent(out TankHealth hp))
            hp.PlayHitFeedback(false);
        CameraShake.Shake(0.2f, 0.22f);
    }

    // The victim's owner moves their own tank, so the push has to be applied there
    [Rpc(SendTo.Owner)]
    void KnockbackRpc(Vector2 velocity)
    {
        knockVel = velocity;
        knockEnd = Time.time + KnockTime;
        isKnocked.Value = true;   // lets every client draw the skid dust
    }
}
