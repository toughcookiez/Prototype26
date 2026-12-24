using UnityEngine;

/// Small shared effect helpers: expanding rings and bursts of cartoon squares.
public static class Fx
{
    static Sprite circle, ring, triangle;
    static Material squareMat;

    public static Sprite Circle
    {
        get
        {
            if (circle == null) circle = MakeSprite(32, 0f);
            return circle;
        }
    }

    public static Sprite RingSprite
    {
        get
        {
            if (ring == null) ring = MakeSprite(128, 0.12f);   // thin outline
            return ring;
        }
    }

    /// A solid wedge pointing along +X (1 unit long, 1 unit wide).
    public static Sprite Triangle
    {
        get
        {
            if (triangle == null)
            {
                const int n = 32;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float half = (1f - x / (float)n) * n * 0.5f;          // narrows toward the tip on the right
                        float a = Mathf.Clamp01(half - Mathf.Abs(y + 0.5f - n * 0.5f) + 0.5f);
                        tex.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                tex.Apply();
                triangle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            }
            return triangle;
        }
    }

    /// radius <= 0 draws a filled disc; otherwise a ring whose thickness is `thickness` of the radius.
    static Sprite MakeSprite(int n, float thickness)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01((1f - d) * r * 0.5f);                     // outer edge
                if (thickness > 0f) a *= Mathf.Clamp01((d - (1f - thickness)) * r * 0.5f);   // cut out the inside
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    /// An outline that expands to `radius` while fading out.
    public static void Ring(Vector2 position, float radius, Color color, float duration)
    {
        var go = new GameObject("Ring Fx");
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = RingSprite;
        sr.color = color;
        sr.sortingOrder = 8;
        go.AddComponent<RingFx>().Init(sr, radius, duration, color);
    }

    /// A burst of squares that fly out and shrink away.
    public static void Burst(Vector2 position, int count, Color color, float speed = 4f, float sizeScale = 1f)
    {
        var go = new GameObject("Burst Fx");
        go.transform.position = position;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f * sizeScale, 0.25f * sizeScale);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
        main.startColor = color;
        main.maxParticles = 200;

        var em = ps.emission; em.enabled = false;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.2f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);

        if (squareMat == null)
            squareMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = TankController.GetSquare() };
        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = squareMat;
        psr.sortingOrder = 12;

        ps.Play();
        ps.Emit(count);
        Object.Destroy(go, 1f);
    }

    /// Squares thrown out in one direction (a cone of +-spread degrees around dir), e.g. sparks off a wall.
    public static void Spray(Vector2 position, Vector2 dir, int count, Color color, float speed, float spread, float sizeScale = 1f, float life = 0.45f)
    {
        var go = new GameObject("Spray Fx");
        go.transform.position = position;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;

        var em = ps.emission; em.enabled = false;
        var shape = ps.shape; shape.enabled = false;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        if (squareMat == null)
            squareMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = TankController.GetSquare() };
        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = squareMat;
        psr.sortingOrder = 12;

        ps.Play();
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;
        for (int i = 0; i < count; i++)
        {
            var v = (Vector2)(Quaternion.Euler(0, 0, Random.Range(-spread, spread)) * dir) * Random.Range(speed * 0.35f, speed);
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = v,
                startLifetime = life * Random.Range(0.6f, 1.2f),
                startSize = Random.Range(0.1f, 0.25f) * sizeScale,
                startColor = color,
                rotation = Random.Range(0f, 360f),
            };
            ps.Emit(p, 1);
        }
        Object.Destroy(go, 1.5f);
    }
}

public class RingFx : MonoBehaviour
{
    SpriteRenderer sr;
    float radius, duration, age;
    Color color;

    public void Init(SpriteRenderer sr, float radius, float duration, Color color)
    {
        this.sr = sr; this.radius = radius; this.duration = duration; this.color = color;
        transform.localScale = Vector3.one * 0.2f;
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = age / duration;
        if (k >= 1f) { Destroy(gameObject); return; }
        float eased = 1f - (1f - k) * (1f - k);   // fast start, slow finish
        transform.localScale = Vector3.one * Mathf.Lerp(0.2f, radius * 2f, eased);
        sr.color = new Color(color.r, color.g, color.b, color.a * (1f - k));
    }
}
