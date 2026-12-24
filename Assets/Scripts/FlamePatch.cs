using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// A patch of fire left on the ground by the Fire Trail card. Every client creates the same patch (for the visuals);
/// only the server's copy deals damage. It burns enemy tanks of whoever dropped it a little at a time, and burns out after 10 seconds.
public class FlamePatch : MonoBehaviour
{
    const float Life = 10f;          // seconds before it burns out
    const float Radius = 0.5f;       // how close a tank has to be to burn
    const float TickTime = 0.5f;     // seconds between burns
    const float TickDamage = 0.25f;  // HP per burn (about 0.5 HP/s, and never stacks: see lastBurn)
    const float FadeTime = 1.5f;     // last seconds: the fire dies down

    // One burn at a time per victim, however many patches they stand in
    static readonly Dictionary<ulong, float> lastBurn = new Dictionary<ulong, float>();
    static Material squareMat;

    ulong owner;
    float age, tickTimer;
    ParticleSystem ps;
    SpriteRenderer glow;
    float emissionRate = 16f;

    public static void Create(Vector2 position, ulong ownerClientId)
    {
        var go = new GameObject("Flame Patch");
        go.transform.position = position;
        var f = go.AddComponent<FlamePatch>();
        f.owner = ownerClientId;
        f.Build();
    }

    void Build()
    {
        // Warm glow on the ground
        var g = new GameObject("Glow");
        g.transform.SetParent(transform, false);
        glow = g.AddComponent<SpriteRenderer>();
        glow.sprite = Fx.Circle;
        glow.color = new Color(1f, 0.45f, 0.1f, 0.3f);
        glow.sortingOrder = -1;
        g.transform.localScale = Vector3.one * 1.5f;

        // Flames: squares that rise, shrink and go yellow -> orange -> red -> gone
        var fire = new GameObject("Flames");
        fire.transform.SetParent(transform, false);
        ps = fire.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.34f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
        main.maxParticles = 80;

        var em = ps.emission; em.rateOverTime = emissionRate;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.32f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);   // flames lick upward
        vel.z = new ParticleSystem.MinMaxCurve(0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.5f), 0f),
                new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.35f),
                new GradientColorKey(new Color(0.85f, 0.15f, 0.05f), 0.8f),
                new GradientColorKey(new Color(0.25f, 0.05f, 0.03f), 1f),
            },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = gradient;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);

        if (squareMat == null)
            squareMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = TankController.GetSquare() };
        var psr = fire.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = squareMat;
        psr.sortingOrder = -1;   // on the ground: tanks drive over it

        ps.Play();
    }

    void Update()
    {
        var mm = MatchManager.Instance;
        // The round ended (or the lobby is back): burn out quickly
        if (mm != null && (mm.Winner.Value != -1 || !mm.GameStarted.Value)) age = Mathf.Max(age, Life - 0.4f);

        age += Time.deltaTime;
        if (age >= Life) { Destroy(gameObject, 1f); ps.Stop(); glow.enabled = false; enabled = false; return; }

        // Flicker, and die down at the end
        float dying = Mathf.Clamp01((Life - age) / FadeTime);
        float flicker = 0.85f + Mathf.Sin(Time.time * 18f + transform.position.x * 7f) * 0.15f;
        glow.color = new Color(1f, 0.45f, 0.1f, 0.3f * dying * flicker);
        glow.transform.localScale = Vector3.one * (1.5f * Mathf.Lerp(0.6f, 1f, dying));
        var em = ps.emission; em.rateOverTime = emissionRate * dying;

        // Damage is the server's call
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer || dying < 1f) return;   // (no burns while it is dying down)
        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = TickTime;

        foreach (var hit in Physics2D.OverlapCircleAll(transform.position, Radius))
        {
            var victim = hit.GetComponentInParent<TankHealth>();
            if (victim == null || !victim.IsAlive || victim.OwnerClientId == owner) continue;   // never burns its own tank

            lastBurn.TryGetValue(victim.OwnerClientId, out float last);
            if (last > Time.time) last = -99f;   // stale entry from an earlier play session
            if (Time.time - last < TickTime * 0.9f) continue;
            lastBurn[victim.OwnerClientId] = Time.time;
            victim.ServerTakeDamage(TickDamage);
        }
    }
}
