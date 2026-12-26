using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// The owner's mouse aims the turret; holding left click fires. Shots go through the server, which decides the
/// bullet's stats (from the shooter's cards) and tells every client to spawn it; only the server's copy deals damage.
public class TankTurret : NetworkBehaviour
{
    [SerializeField] Transform turret;   // pivot at the tank's centre, barrel along +X
    [SerializeField] Transform muzzle;   // bullet spawn point at the tip of the barrel
    [SerializeField] float turretTurnSpeed = 900f;   // degrees per second
    [SerializeField] float fireRate = 4f;            // shots per second
    [SerializeField] float bulletSpeed = 14f;
    [SerializeField] float bulletLifetime = 2f;
    [SerializeField] int bulletDamage = 1;
    [SerializeField] float recoil = 0.15f;           // barrel kick distance
    [SerializeField] float spreadDegrees = 10f;      // angle between bullets of a multi-shot
    [SerializeField] float chargeTime = 1f;          // Overcharge: seconds to reach a full charge
    [SerializeField] AudioClip[] shootClips;         // filled automatically from Assets/Audio/Shoot (Tools/Setup Shoot Sounds)
    [SerializeField, Range(0f, 1f)] float shootVolume = 0.35f;

    readonly NetworkVariable<float> aimAngle = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    // Charge level (0..1) published by the owner so the other player can see the charge orb; -1 = not charging
    readonly NetworkVariable<float> chargeLevel = new NetworkVariable<float>(-1f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    TankHealth health;
    TankUpgrades upgrades;
    TankStats Stats => upgrades != null ? upgrades.Stats : DefaultStats;
    static readonly TankStats DefaultStats = new TankStats();
    float FireRate => fireRate * Stats.fireRateMult;

    const float LaserPitchMin = 2f, LaserPitchMax = 2.6f;   // laser loop playback speed: empty charge -> full charge
    float nextShot;          // owner-side rate limit
    float nextServerShot;    // server-side rate limit
    Vector3 turretRest;
    Vector3 recoilOffset;

    // Overcharge state (owner only)
    bool charging;
    float chargeStart;
    SpriteRenderer chargeOrb, chargeGlow;
    SpriteRenderer[] chargeRings;
    ParticleSystem chargeParticles;
    GameObject chargeRoot;
    bool chargeWasFull;

    void Awake()
    {
        health = GetComponent<TankHealth>();
        upgrades = GetComponent<TankUpgrades>();
        if (turret != null) turretRest = turret.localPosition;
    }

    void Update()
    {
        if (!IsSpawned || turret == null) return;

        if (IsOwner) OwnerUpdate();
        else
        {
            turret.rotation = Quaternion.Euler(0, 0, Mathf.MoveTowardsAngle(turret.eulerAngles.z, aimAngle.Value, 1440f * Time.deltaTime));
            bool alive = health == null || health.IsAlive;
            if (alive && chargeLevel.Value >= 0f) ShowChargeOrb(chargeLevel.Value);
            else HideChargeFx();
        }

        UpdateMuzzleFlash();

        // Recoil recovery (runs on every client)
        recoilOffset = Vector3.Lerp(recoilOffset, Vector3.zero, 20f * Time.deltaTime);
        turret.localPosition = turretRest + transform.InverseTransformVector(recoilOffset);
    }

    void OwnerUpdate()
    {
        var mouse = Mouse.current;
        var cam = Camera.main;
        bool alive = (health == null || health.IsAlive) && !MainMenuUI.ScreenOpen;   // no shooting while the lobby or game over screen is up
        if (mouse == null || cam == null || !alive) { StopCharging(); return; }

        Vector2 mouseWorld = cam.ScreenToWorldPoint(mouse.position.ReadValue());
        Vector2 to = mouseWorld - (Vector2)turret.position;
        if (to.sqrMagnitude > 0.0001f)
        {
            float target = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
            float angle = Mathf.MoveTowardsAngle(turret.eulerAngles.z, target, turretTurnSpeed * Time.deltaTime);
            turret.rotation = Quaternion.Euler(0, 0, angle);
            if (Mathf.Abs(Mathf.DeltaAngle(angle, aimAngle.Value)) > 0.25f) aimAngle.Value = angle;
        }

        if (Stats.overcharge) Overcharge(mouse);
        else if (mouse.leftButton.isPressed && Time.time >= nextShot) Fire(0f);
    }

    // Overcharge card: hold to charge, release to fire a bigger, faster, harder-hitting shot
    void Overcharge(Mouse mouse)
    {
        if (!charging && mouse.leftButton.wasPressedThisFrame && Time.time >= nextShot)
        {
            charging = true;
            chargeStart = Time.time;
        }
        if (!charging) return;

        float charge = Mathf.Clamp01((Time.time - chargeStart) / chargeTime);
        ShowChargeOrb(charge);
        if (Mathf.Abs(chargeLevel.Value - charge) > 0.02f || (charge >= 1f && chargeLevel.Value < 1f)) chargeLevel.Value = charge;

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            StopCharging();
            Fire(charge);
        }
    }

    void ShowChargeOrb(float charge)
    {
        if (chargeRoot == null) BuildChargeFx();
        if (!chargeRoot.activeSelf) StartChargeSound();
        chargeRoot.SetActive(true);

        bool full = charge >= 1f;
        if (chargeSrc != null && chargeSrc.loop) chargeSrc.pitch = Mathf.Lerp(LaserPitchMin, LaserPitchMax, charge);   // the laser gets faster as the shot fills
        Color cool = new Color(1f, 0.9f, 0.4f), hot = new Color(1f, 0.3f, 0.2f);
        Color col = Color.Lerp(cool, hot, charge);

        // Core orb: grows, trembles a little as it fills, pulses when full
        float pulse = full ? 1f + 0.15f * Mathf.Sin(Time.time * 30f) : 1f + 0.06f * Mathf.Sin(Time.time * 40f) * charge;
        chargeOrb.transform.localScale = Vector3.one * Mathf.Lerp(0.08f, 0.4f, charge) * pulse;
        chargeOrb.color = Color.Lerp(col, Color.white, 0.35f + 0.4f * charge);

        // Soft glow behind the core
        chargeGlow.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 0.95f, charge) * (1f + 0.1f * Mathf.Sin(Time.time * 18f));
        var g = col; g.a = Mathf.Lerp(0.15f, 0.4f, charge); chargeGlow.color = g;

        // Rings that keep collapsing into the orb (faster as it fills)
        float speed = Mathf.Lerp(1.6f, 4f, charge);
        for (int i = 0; i < chargeRings.Length; i++)
        {
            float t = Mathf.Repeat(Time.time * speed + i * 0.5f, 1f);   // 0 = far out, 1 = at the orb
            chargeRings[i].transform.localScale = Vector3.one * Mathf.Lerp(1.4f, 0.2f, t) * Mathf.Lerp(0.6f, 1f, charge);
            var rc = col; rc.a = Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(0.35f, 0.9f, charge);
            chargeRings[i].color = rc;
        }

        // Squares streaming in toward the muzzle
        var em = chargeParticles.emission;
        em.rateOverTime = Mathf.Lerp(10f, 60f, charge);
        var main = chargeParticles.main;
        main.startColor = Color.Lerp(Color.white, col, 0.5f);

        // One-off pop the moment it is fully charged
        if (full && !chargeWasFull)
        {
            Vector2 p = chargeRoot.transform.position;
            Fx.Ring(p, 0.8f, hot, 0.25f);
            Fx.Burst(p, 10, Color.white, 5f, 0.8f);
        }
        chargeWasFull = full;
    }

    void BuildChargeFx()
    {
        chargeRoot = new GameObject("Charge Fx");
        chargeRoot.transform.SetParent(muzzle != null ? muzzle : turret, false);

        SpriteRenderer Part(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(chargeRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = order;
            return sr;
        }

        chargeGlow = Part("Glow", Fx.Circle, 6);
        chargeOrb = Part("Orb", Fx.Circle, 8);
        chargeRings = new[] { Part("Ring A", Fx.RingSprite, 7), Part("Ring B", Fx.RingSprite, 7) };

        var ps = new GameObject("Charge Particles");
        ps.transform.SetParent(chargeRoot.transform, false);
        chargeParticles = ps.AddComponent<ParticleSystem>();
        chargeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = chargeParticles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;   // follows the muzzle
        main.startLifetime = 0.3f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
        main.maxParticles = 120;
        var shape = chargeParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.7f; shape.radiusThickness = 0f;   // spawn on the edge
        var vel = chargeParticles.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = 0f; vel.y = 0f; vel.z = 0f;
        vel.radial = -0.7f / 0.3f;                                    // reach the centre as they expire
        var size = chargeParticles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.2f)));
        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = TankController.GetSquare() };
        psr.sortingOrder = 9;
        chargeParticles.Play();
    }

    void HideChargeFx()
    {
        if (chargeRoot != null && chargeRoot.activeSelf) StopChargeSound();
        if (chargeRoot != null) chargeRoot.SetActive(false);
        chargeWasFull = false;
    }

    // Charge-up sound: starts when the charge begins (on every client) and cuts off when it ends
    AudioSource chargeSrc;

    void StartChargeSound()
    {
        // The laser loop (if there is one) plays for as long as the charge is held; otherwise the old one-shot charge sounds
        var laser = Sfx.Pick(Sfx.Bank != null ? Sfx.Bank.laserLoop : null);
        var clip = laser != null ? laser : Sfx.Pick(Sfx.Bank != null ? Sfx.Bank.charge : null);
        if (clip == null) return;
        if (chargeSrc == null)
        {
            chargeSrc = gameObject.AddComponent<AudioSource>();
            chargeSrc.playOnAwake = false;
            chargeSrc.spatialBlend = 0f;
        }
        chargeSrc.clip = clip;
        chargeSrc.loop = laser != null;
        chargeSrc.pitch = LaserPitchMin;
        chargeSrc.volume = Sfx.ChargeVol * GameAudio.Sfx * (IsOwner ? 1f : 0.8f);
        chargeSrc.Play();
    }

    void StopChargeSound()
    {
        if (chargeSrc != null) chargeSrc.Stop();
    }

    void StopCharging()
    {
        charging = false;
        HideChargeFx();
        if (IsSpawned && IsOwner && chargeLevel.Value >= 0f) chargeLevel.Value = -1f;
    }

    void Fire(float charge)
    {
        nextShot = Time.time + 1f / FireRate;
        Vector2 pos = muzzle != null ? muzzle.position : turret.position;
        FireRpc(pos, turret.right, charge);
    }

    [Rpc(SendTo.Server)]
    void FireRpc(Vector2 position, Vector2 direction, float charge)
    {
        if (health != null && !health.IsAlive) return;
        if (Time.time < nextServerShot) return;               // basic anti-spam
        nextServerShot = Time.time + 0.8f / FireRate;

        // The server works out the bullet from the shooter's cards, so every client spawns the same thing
        var st = Stats;
        charge = st.overcharge ? Mathf.Clamp01(charge) : 0f;
        float damage = (bulletDamage + st.bulletDamageAdd) * st.bulletDamageMult * (1f + 2f * charge);
        float speed = bulletSpeed * st.bulletSpeedMult * (1f + 0.5f * charge);
        float size = 0.25f * (1f + charge);
        SpawnBulletsRpc(position, direction, speed, damage, size, st.bulletBounces, st.bulletPierce, st.homingTurnRate, 1 + st.extraBullets);
    }

    [Rpc(SendTo.Everyone)]
    void SpawnBulletsRpc(Vector2 position, Vector2 direction, float speed, float damage, float size, int bounces, int pierce, float homing, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float offset = (i - (count - 1) / 2f) * spreadDegrees;   // fan the bullets out around the aim direction
            Vector2 dir = Quaternion.Euler(0, 0, offset) * direction;
            Bullet.Spawn(position, dir, speed, bulletLifetime, gameObject, damage, size, bounces, pierce, homing);
        }
        recoilOffset = -(Vector3)direction.normalized * recoil;
        PlayMuzzleEffect(size);
        PlayShootSound(size);
    }

    // ---- Shoot sound (every client, once per volley) ----
    AudioSource audioSrc;
    int lastClip = -1;

    void PlayShootSound(float size)
    {
        if (shootClips == null || shootClips.Length == 0) return;
        if (audioSrc == null)
        {
            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.spatialBlend = 0f;   // plain 2D, so both players hear every shot clearly
        }

        // Pick a random variation, never the same one twice in a row
        int i = Random.Range(0, shootClips.Length);
        if (shootClips.Length > 1 && i == lastClip) i = (i + 1) % shootClips.Length;
        lastClip = i;

        float k = Mathf.Max(1f, size / 0.25f);                 // bigger (charged) shots are deeper and louder
        audioSrc.pitch = Random.Range(0.94f, 1.06f) / Mathf.Sqrt(k);
        audioSrc.PlayOneShot(shootClips[i], shootVolume * (IsOwner ? 1f : 0.8f) * Mathf.Min(1.4f, k));
    }

    // ---- Muzzle effect (every client, once per volley) ----
    ParticleSystem muzzlePuff;
    SpriteRenderer muzzleFlash;
    float flashLeft;

    void PlayMuzzleEffect(float size)
    {
        var parent = muzzle != null ? muzzle : turret;
        if (parent == null) return;
        float k = size / 0.25f;   // 1 for a normal shot, up to 2 for a full charge

        if (muzzlePuff == null)
        {
            var go = new GameObject("Muzzle Puff");
            go.transform.SetParent(parent, false);
            muzzlePuff = go.AddComponent<ParticleSystem>();
            muzzlePuff.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = muzzlePuff.main;
            main.playOnAwake = false; main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.85f, 0.3f));
            main.maxParticles = 60;
            var em = muzzlePuff.emission; em.enabled = false;
            var shape = muzzlePuff.shape;
            shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 22f; shape.radius = 0.03f;
            shape.rotation = new Vector3(0f, 90f, 0f);   // cone points along the barrel (+X)
            var size2 = muzzlePuff.sizeOverLifetime; size2.enabled = true;
            size2.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = TankController.GetSquare() };
            psr.sortingOrder = 9;
            muzzlePuff.Play();

            var fl = new GameObject("Muzzle Flash");
            fl.transform.SetParent(parent, false);
            muzzleFlash = fl.AddComponent<SpriteRenderer>();
            muzzleFlash.sprite = Fx.Circle; muzzleFlash.sortingOrder = 9; muzzleFlash.enabled = false;
        }

        muzzlePuff.Emit(Mathf.RoundToInt(6 * k));

        // Quick bright flash that shrinks away
        flashLeft = 0.07f;
        muzzleFlash.enabled = true;
        muzzleFlash.transform.localScale = Vector3.one * 0.5f * k;
        muzzleFlash.color = new Color(1f, 0.95f, 0.7f, 0.9f);
    }

    void UpdateMuzzleFlash()
    {
        if (muzzleFlash == null || !muzzleFlash.enabled) return;
        flashLeft -= Time.deltaTime;
        if (flashLeft <= 0f) { muzzleFlash.enabled = false; return; }
        float t = flashLeft / 0.07f;
        muzzleFlash.transform.localScale *= 1f - 6f * Time.deltaTime;
        var c = muzzleFlash.color; c.a = 0.9f * t; muzzleFlash.color = c;
    }
}
