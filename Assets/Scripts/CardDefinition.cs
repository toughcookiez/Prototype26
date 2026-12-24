using UnityEngine;

/// One upgrade card. Create new ones via Assets > Create > Tank > Card and save them in Assets/Resources/Cards.
/// The built-in fields cover simple stat changes. For anything custom, subclass this and override Apply.
[CreateAssetMenu(menuName = "Tank/Card", fileName = "New Card")]
public class CardDefinition : ScriptableObject
{
    public string displayName = "New Card";
    [TextArea] public string description;
    public Color color = new Color(0.9f, 0.9f, 0.9f);

    [Header("Multipliers (1 = no change)")]
    public float moveSpeedMult = 1f;
    public float hullTurnMult = 1f;
    public float dashCooldownMult = 1f;
    public float dashDurationMult = 1f;
    public float fireRateMult = 1f;
    public float bulletSpeedMult = 1f;
    public float bulletDamageMult = 1f;

    [Header("Flat bonuses")]
    public int bulletDamageAdd = 0;
    public int maxHealthAdd = 0;
    public int bulletBounces = 0;
    public int bulletPierce = 0;
    public int extraBullets = 0;
    public int maxMines = 0;
    public float regenPerSecond = 0f;
    public float homingTurnRate = 0f;

    [Header("Abilities")]
    [UnityEngine.Serialization.FormerlySerializedAs("dashShockwave")] public bool dashRam;
    public bool overcharge;
    public bool dashShield;
    public bool dashFire;

    /// Called on every client (and the server) to build a tank's stats from its cards.
    public virtual void Apply(TankStats s)
    {
        s.moveSpeedMult *= moveSpeedMult;
        s.hullTurnMult *= hullTurnMult;
        s.dashCooldownMult *= dashCooldownMult;
        s.dashDurationMult *= dashDurationMult;
        s.fireRateMult *= fireRateMult;
        s.bulletSpeedMult *= bulletSpeedMult;
        s.bulletDamageMult *= bulletDamageMult;

        s.bulletDamageAdd += bulletDamageAdd;
        s.maxHealthAdd += maxHealthAdd;
        s.bulletBounces += bulletBounces;
        s.bulletPierce += bulletPierce;
        s.extraBullets += extraBullets;
        s.maxMines += maxMines;
        s.regenPerSecond += regenPerSecond;
        s.homingTurnRate += homingTurnRate;

        s.dashRam |= dashRam;
        s.overcharge |= overcharge;
        s.dashShield |= dashShield;
        s.dashFire |= dashFire;
    }
}
