using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

/// Server-authoritative health. Shows a small health bar and hides the tank while dead.
public class TankHealth : NetworkBehaviour
{
    [SerializeField] int maxHealth = 5;

    public NetworkVariable<float> Health = new NetworkVariable<float>(0f);   // server writes, everyone reads
    public bool IsAlive => Health.Value > 0;
    public float MaxHealth => maxHealth + (upgrades != null ? upgrades.Stats.maxHealthAdd : 0);

    SpriteRenderer barBack, barFill;
    SpriteRenderer[] bodyRenderers;
    Collider2D col;
    Rigidbody2D rb;
    TankUpgrades upgrades;
    ParticleSystem sparks;
    Coroutine flashRoutine;
    Color[] flashOriginal;
    float barTimer;                 // seconds the over-tank bar stays visible after a hit
    const float BarShowTime = 2f, BarFadeTime = 0.5f;

    void Awake()
    {
        col = GetComponent<Collider2D>();
        rb = GetComponent<Rigidbody2D>();
        upgrades = GetComponent<TankUpgrades>();
        BuildBar();
        BuildSparks();
    }

    public override void OnNetworkSpawn()
    {
        bodyRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        Health.OnValueChanged += OnHealthChanged;
        if (IsServer) Health.Value = MaxHealth;
        if (IsOwner) PlaceAt(MatchManager.SpawnPoint(OwnerClientId));
        ApplyState();
    }

    public override void OnNetworkDespawn() => Health.OnValueChanged -= OnHealthChanged;

    void OnHealthChanged(float previous, float current)
    {
        if (current < previous)
        {
            barTimer = BarShowTime;   // flash the bar when hurt
            // Tiny losses (flame burns) get a quiet version of the feedback, or standing in fire would be constant noise
            PlayHitFeedback(current <= 0, light: previous - current < 0.4f && current > 0);
        }
        ApplyState();
    }

    float regenAcc, lastHitSound = -1f;

    void Update()
    {
        // Regeneration card (server heals; the new value syncs to everyone)
        if (IsServer && IsSpawned && IsAlive && upgrades != null && upgrades.Stats.regenPerSecond > 0f && Health.Value < MaxHealth)
        {
            regenAcc += upgrades.Stats.regenPerSecond * Time.deltaTime;
            if (regenAcc >= 0.25f)   // heal in small chunks so the synced value isn't updated every frame
            {
                Health.Value = Mathf.Min(MaxHealth, Health.Value + regenAcc);
                regenAcc = 0f;
            }
        }
        else regenAcc = 0f;

        if (barBack == null) return;
        barTimer -= Time.deltaTime;
        bool show = IsAlive && barTimer > 0f;
        barBack.enabled = barFill.enabled = show;
        if (!show) return;

        float a = Mathf.Clamp01(barTimer / BarFadeTime);   // fade out over the last half second
        var back = barBack.color; back.a = 0.6f * a; barBack.color = back;
        var fill = barFill.color; fill.a = a; barFill.color = fill;
    }

    // ---- Hit feedback (runs on every client) ----
    public void PlayHitFeedback(bool died, bool light = false)
    {
        if (light)
        {
            // Just a few sparks and a short white blink: no sound, no screen shake
            sparks.transform.position = transform.position;
            sparks.Emit(3);
            if (flashRoutine != null) { StopCoroutine(flashRoutine); RestoreColors(); }
            flashRoutine = StartCoroutine(Flash(0.05f));
            return;
        }

        // Sound (guarded so a ram hit that also does damage doesn't play it twice)
        if (Time.time - lastHitSound > 0.08f)
        {
            lastHitSound = Time.time;
            if (died) Sfx.Explosion();
            Sfx.TankHit(died);
        }

        // Burst of white squares
        sparks.transform.position = transform.position;
        sparks.Emit(died ? 28 : 10);

        // White flash
        if (flashRoutine != null) { StopCoroutine(flashRoutine); RestoreColors(); }
        flashRoutine = StartCoroutine(Flash(died ? 0.15f : 0.08f));

        PostFx.Hit(IsOwner ? (died ? 0.9f : 0.5f) : (died ? 0.5f : 0.2f));

        // Screen shake: strongest for the player who got hit
        CameraShake.Shake(IsOwner ? (died ? 0.2f : 0.1f) : (died ? 0.1f : 0.03f), died ? 0.25f : 0.15f);
    }

    IEnumerator Flash(float duration)
    {
        var renderers = bodyRenderers;
        flashOriginal = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || renderers[i] == barBack || renderers[i] == barFill) continue;
            flashOriginal[i] = renderers[i].color;
            renderers[i].color = Color.white;
        }
        yield return new WaitForSeconds(duration);
        RestoreColors();
        flashRoutine = null;
    }

    void RestoreColors()
    {
        if (flashOriginal == null || bodyRenderers == null) return;
        for (int i = 0; i < bodyRenderers.Length && i < flashOriginal.Length; i++)
            if (bodyRenderers[i] != null && bodyRenderers[i] != barBack && bodyRenderers[i] != barFill) bodyRenderers[i].color = flashOriginal[i];
        flashOriginal = null;
    }

    void BuildSparks()
    {
        var go = new GameObject("Hit Sparks");
        go.transform.SetParent(transform, false);
        sparks = go.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = sparks.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
        main.startColor = Color.white;
        main.maxParticles = 100;

        var em = sparks.emission; em.enabled = false;       // only emitted manually
        var shape = sparks.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.3f;

        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var rot = sparks.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);

        var psr = go.GetComponent<ParticleSystemRenderer>();
        var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = TankController.GetSquare() };
        psr.sharedMaterial = mat;
        psr.sortingOrder = 12;   // above the tank
        sparks.Play();
    }

    // ---- Server API ----
    /// True once this tank has lost health in the current round (for the Untouchable achievement).
    public bool DamagedThisRound { get; private set; }

    public void ServerTakeDamage(float amount, HitInfo hit = default)
    {
        if (!IsServer || !IsAlive) return;

        // Dash Shield card: nothing gets through while the tank is dashing
        if (TryGetComponent(out TankUpgrades up) && up.Stats.dashShield && TryGetComponent(out TankController tc) && tc.IsDashingNow)
        {
            ShieldBlockRpc();
            return;
        }

        Health.Value = Mathf.Max(0f, Health.Value - amount);
        DamagedThisRound = true;
        if (Health.Value <= 0f)
        {
            Achievements.ServerOnKill(hit, OwnerClientId);   // before the round logic, which may end the match
            if (MatchManager.Instance != null) MatchManager.Instance.ServerOnTankDied();
        }
    }

    /// A hit bounced off the dash shield: a flash of cyan on every screen.
    [Rpc(SendTo.Everyone)]
    void ShieldBlockRpc()
    {
        var shield = new Color(0.45f, 0.9f, 1f);
        Fx.Ring(transform.position, 1.7f, shield, 0.25f);
        Fx.Burst(transform.position, 8, shield, 5f, 0.8f);
        Sfx.ShieldBlock();
    }

    public void ServerRespawn()
    {
        if (!IsServer) return;
        DamagedThisRound = false;
        Health.Value = MaxHealth;
        RespawnRpc(MatchManager.SpawnPoint(OwnerClientId));
    }

    [Rpc(SendTo.Owner)]
    void RespawnRpc(Vector2 position) => PlaceAt(position);

    void PlaceAt(Vector2 position)
    {
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.position = position; }
        transform.position = position;
        var nt = GetComponent<NetworkTransform>();
        if (nt != null && IsSpawned) nt.Teleport(position, Quaternion.identity, transform.localScale);
    }

    // ---- Visuals ----
    void ApplyState()
    {
        bool alive = IsAlive;
        if (bodyRenderers != null)
            foreach (var r in bodyRenderers)
                if (r != null && r != barBack && r != barFill) r.enabled = alive;
        if (col != null) col.enabled = alive;
        if (alive && barFill != null)
        {
            float f = Mathf.Clamp01(Health.Value / MaxHealth);
            barFill.transform.localScale = new Vector3(1.0f * f, 0.12f, 1f);
            barFill.transform.localPosition = new Vector3(-0.5f * (1f - f), 1.0f, 0f);
            barFill.color = Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.3f, 0.9f, 0.4f), f);
        }
    }

    void BuildBar()
    {
        var white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        barBack = MakeBarPart("HealthBar Back", white, new Color(0, 0, 0, 0.6f), new Vector3(1.06f, 0.18f, 1f), 10);
        barBack.transform.localPosition = new Vector3(0, 1.0f, 0);
        barFill = MakeBarPart("HealthBar Fill", white, Color.green, new Vector3(1.0f, 0.12f, 1f), 11);
    }

    SpriteRenderer MakeBarPart(string name, Sprite sprite, Color color, Vector3 scale, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localScale = scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite; sr.color = color; sr.sortingOrder = order;
        return sr;
    }
}
