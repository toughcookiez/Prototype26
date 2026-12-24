using UnityEditor;
using UnityEngine;

/// Creates the card assets (any that are missing) and adds the card components to the Tank prefab.
/// Runs automatically when something is missing; re-run via Tools/Setup Cards.
[InitializeOnLoad]
public static class CardSetup
{
    const string CardDir = "Assets/Resources/Cards";
    const string TankPrefab = "Assets/Prefabs/Tank.prefab";

    static CardSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            Setup();
        };
    }

    [MenuItem("Tools/Setup Cards")]
    public static void Setup()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(CardDir)) AssetDatabase.CreateFolder("Assets/Resources", "Cards");

        // Remove the early placeholder cards
        foreach (var old in new[] { "Swift Treads", "Rapid Fire", "Heavy Shells", "Armor Plating", "Afterburner", "Dash Shockwave" })
            AssetDatabase.DeleteAsset($"{CardDir}/{old}.asset");

        var red = new Color(0.95f, 0.5f, 0.45f);
        var green = new Color(0.5f, 0.85f, 0.55f);
        var blue = new Color(0.55f, 0.7f, 0.95f);
        var gold = new Color(1f, 0.82f, 0.45f);
        var purple = new Color(0.8f, 0.62f, 0.95f);

        int created = 0;
        created += Make("Glass Cannon", "+2 damage\n-2 max health", red, c => { c.bulletDamageAdd = 2; c.maxHealthAdd = -2; });
        created += Make("Tank Build", "+3 max health\n-15% move speed", green, c => { c.maxHealthAdd = 3; c.moveSpeedMult = 0.85f; });
        created += Make("Blink", "Dash recharges twice as fast", purple, c => c.dashCooldownMult = 0.5f);
        created += Make("Sniper", "+60% bullet speed\n+1 damage, +25% more\n-30% fire rate", gold, c => { c.bulletSpeedMult = 1.6f; c.bulletDamageAdd = 1; c.bulletDamageMult = 1.25f; c.fireRateMult = 0.7f; });
        created += Make("Ricochet", "Bullets bounce off walls once", blue, c => c.bulletBounces = 1);
        created += Make("Piercing Rounds", "Bullets pass through the enemy", red, c => c.bulletPierce = 1);
        created += Make("Triple Shot", "Fire 3 bullets in a spread\nEach bullet deals half damage\n-20% fire rate", gold, c => { c.extraBullets = 2; c.bulletDamageMult = 0.5f; c.fireRateMult = 0.8f; });
        created += Make("Longer Dash", "Dash lasts twice as long", purple, c => c.dashDurationMult = 2f);
        created += Make("Regeneration", "Slowly heal over time", green, c => c.regenPerSecond = 0.15f);
        created += Make("Mines", "Every dash drops a mine\nUp to 3 at once", red, c => c.maxMines = 3);
        created += Make("Battering Ram", "Your dash knocks enemies back", blue, c => c.dashRam = true);
        created += Make("Homing Shells", "Bullets curve toward the enemy\n-30% fire rate", purple, c => { c.homingTurnRate = 100f; c.fireRateMult = 0.7f; });
        created += Make("Overcharge", "Hold fire to charge a bigger, faster, stronger shot", gold, c => c.overcharge = true);
        created += Make("Dash Shield", "Immune to damage while dashing\nDash recharges 25% slower", blue, c => { c.dashShield = true; c.dashCooldownMult = 1.25f; });
        created += Make("Fire Trail", "Your dash leaves flames behind\nThey burn enemies for 10 seconds", new Color(1f, 0.6f, 0.25f), c => c.dashFire = true);
        created += Make("Sprinter", "+40% move speed\n-20% turning speed", green, c => { c.moveSpeedMult = 1.4f; c.hullTurnMult = 0.8f; });
        created += Make("Hair Trigger", "+50% fire rate\n-25% bullet speed", gold, c => { c.fireRateMult = 1.5f; c.bulletSpeedMult = 0.75f; });
        if (created > 0) { AssetDatabase.SaveAssets(); Debug.Log($"Created {created} card(s) in {CardDir}."); }

        // Card components on the player prefab
        if (AssetDatabase.LoadAssetAtPath<GameObject>(TankPrefab) == null) return;
        var root = PrefabUtility.LoadPrefabContents(TankPrefab);
        try
        {
            bool changed = false;
            if (root.GetComponent<TankUpgrades>() == null) { root.AddComponent<TankUpgrades>(); changed = true; }
            if (root.GetComponent<TankMines>() == null) { root.AddComponent<TankMines>(); changed = true; }
            if (changed) { PrefabUtility.SaveAsPrefabAsset(root, TankPrefab); Debug.Log("Updated the Tank prefab with card components."); }
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static int Make(string name, string description, Color color, System.Action<CardDefinition> configure)
    {
        string path = $"{CardDir}/{name}.asset";
        if (AssetDatabase.LoadAssetAtPath<CardDefinition>(path) != null) return 0;   // keep any edits you've made
        var card = ScriptableObject.CreateInstance<CardDefinition>();
        card.displayName = name;
        card.description = description;
        card.color = color;
        configure(card);
        AssetDatabase.CreateAsset(card, path);
        return 1;
    }
}
