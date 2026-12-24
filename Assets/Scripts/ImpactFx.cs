using UnityEngine;

/// Big hit effects. Right now: a charged / overcharged shot slamming into a wall.
public static class ImpactFx
{
    /// point/normal: where the shot touched the wall and which way the wall faces. power 0..1 is how charged the shot was.
    /// finalHit is false for a bounce (a smaller version of the effect).
    public static void ChargedWallHit(Vector2 point, Vector2 normal, float power, Color hot, bool finalHit)
    {
        Vector2 lifted = point + normal * 0.05f;

        // Flash: a white-hot core inside a bigger orange glow
        Flash(lifted, 1.3f + 1.6f * power, new Color(hot.r, 0.8f, 0.4f, 0.85f), 0.16f);
        Flash(lifted, 0.7f + 0.8f * power, Color.white, 0.09f);

        // Shockwave rings
        Fx.Ring(point, 1.2f + 2f * power, hot, 0.3f);
        Fx.Ring(point, 0.6f + 1f * power, Color.white, 0.18f);

        // Sparks and embers thrown back off the wall, plus a little dust
        Fx.Spray(point, normal, 12 + Mathf.RoundToInt(14f * power), Color.Lerp(hot, Color.white, 0.5f), 9f + 5f * power, 55f, 0.8f + 0.6f * power, 0.4f);
        Fx.Spray(point, normal, 7 + Mathf.RoundToInt(6f * power), hot, 5.5f, 80f, 1.3f, 0.6f);
        Fx.Spray(point, normal, 6, new Color(0.78f, 0.7f, 0.58f), 3.5f, 75f, 1.5f, 0.7f);

        CameraShake.Shake((0.09f + 0.12f * power) * (finalHit ? 1f : 0.5f), 0.18f);
    }

    /// A burst of light that grows quickly and fades.
    static void Flash(Vector2 position, float size, Color color, float duration)
    {
        var go = new GameObject("Impact Flash");
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Fx.Circle;
        sr.color = color;
        sr.sortingOrder = 9;
        go.AddComponent<SpriteFade>().Init(sr, Vector3.one * size * 0.4f, Vector3.one * size, duration, 0f);
    }

}

/// Scales a sprite from one size to another over its life and fades it out (after holding fully visible for `hold` of the time).
public class SpriteFade : MonoBehaviour
{
    SpriteRenderer sr;
    Vector3 from, to;
    float duration, hold, age;
    Color color;

    public void Init(SpriteRenderer sr, Vector3 from, Vector3 to, float duration, float hold)
    {
        this.sr = sr; this.from = from; this.to = to; this.duration = duration; this.hold = hold;
        color = sr.color;
        transform.localScale = from;
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / duration);
        float grow = 1f - (1f - k) * (1f - k);   // ease-out
        transform.localScale = Vector3.Lerp(from, to, grow);
        float a = k < hold ? 1f : 1f - (k - hold) / (1f - hold);
        sr.color = new Color(color.r, color.g, color.b, color.a * a);
        if (k >= 1f) Destroy(gameObject);
    }
}
