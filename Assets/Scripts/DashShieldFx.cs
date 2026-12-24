using UnityEngine;

/// The glowing bubble around a tank that has the Dash Shield card while it dashes. Added to the tank automatically.
public class DashShieldFx : MonoBehaviour
{
    TankController tank;
    TankUpgrades upgrades;
    Transform bubble;
    SpriteRenderer glow, ring;
    float amount;   // 0 = hidden, 1 = fully shown

    static readonly Color Shield = new Color(0.45f, 0.9f, 1f);

    void Awake()
    {
        tank = GetComponent<TankController>();
        upgrades = GetComponent<TankUpgrades>();
    }

    void Update()
    {
        bool active = tank != null && upgrades != null && upgrades.Stats.dashShield && tank.IsDashingNow;
        amount = Mathf.MoveTowards(amount, active ? 1f : 0f, Time.deltaTime * 10f);

        if (amount <= 0f)
        {
            if (bubble != null) bubble.gameObject.SetActive(false);
            return;
        }
        if (bubble == null) Build();
        bubble.gameObject.SetActive(true);

        float pulse = 1f + Mathf.Sin(Time.time * 25f) * 0.05f;
        bubble.localScale = Vector3.one * (1.9f * pulse * Mathf.Lerp(0.7f, 1f, amount));
        glow.color = new Color(Shield.r, Shield.g, Shield.b, 0.28f * amount);
        ring.color = new Color(1f, 1f, 1f, 0.9f * amount);
    }

    void Build()
    {
        bubble = new GameObject("Dash Shield").transform;
        bubble.SetParent(transform, false);

        var g = new GameObject("Glow");
        g.transform.SetParent(bubble, false);
        glow = g.AddComponent<SpriteRenderer>();
        glow.sprite = Fx.Circle;
        glow.sortingOrder = 7;

        var r = new GameObject("Ring");
        r.transform.SetParent(bubble, false);
        ring = r.AddComponent<SpriteRenderer>();
        ring.sprite = Fx.RingSprite;
        ring.sortingOrder = 8;
    }
}
