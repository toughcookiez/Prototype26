/// Everything a card can change about a tank. Cards modify a fresh copy of this each time the card list changes,
/// so effects never stack by accident. Add new fields here when you design a card that needs a new stat.
public class TankStats
{
    // Multipliers (1 = unchanged)
    public float moveSpeedMult = 1f;
    public float hullTurnMult = 1f;
    public float dashCooldownMult = 1f;
    public float dashDurationMult = 1f;
    public float fireRateMult = 1f;
    public float bulletSpeedMult = 1f;
    public float bulletDamageMult = 1f;   // multiplies bullet damage (after flat bonuses)

    // Flat bonuses
    public int bulletDamageAdd = 0;
    public int maxHealthAdd = 0;
    public int bulletBounces = 0;      // wall bounces per bullet
    public int bulletPierce = 0;       // extra tanks a bullet passes through
    public int extraBullets = 0;       // 2 = triple shot
    public int maxMines = 0;           // mines that can be active at once
    public float regenPerSecond = 0f;  // HP per second
    public float homingTurnRate = 0f;  // degrees per second bullets can turn toward the enemy

    // Abilities
    public bool dashRam = false;
    public bool overcharge = false;
    public bool dashShield = false;   // immune to damage while dashing
    public bool dashFire = false;     // dashing leaves flames that burn enemies
}
