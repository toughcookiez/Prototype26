using System.Linq;
using UnityEditor;
using UnityEngine;

/// Wires the audio in Assets/Audio into the game, so new clips dropped into those folders are picked up automatically.
///  - Shoot/            -> the Tank prefab's TankTurret.shootClips
///  - everything else   -> Assets/Resources/SfxBank.asset (see Sfx.cs)
/// Runs on recompile; re-run via Tools/Setup Sounds.
[InitializeOnLoad]
public static class SoundSetup
{
    const string AudioDir = "Assets/Audio";
    const string TankPrefab = "Assets/Prefabs/Tank.prefab";
    const string BankPath = "Assets/Resources/SfxBank.asset";

    static SoundSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            Setup();
        };
    }

    [MenuItem("Tools/Setup Sounds")]
    public static void Setup()
    {
        if (!AssetDatabase.IsValidFolder(AudioDir)) return;
        SetupShoot();
        SetupBank();
    }

    // Clips from one folder (sorted by name), or a single file when the path ends in an audio extension
    static AudioClip[] Clips(string path)
    {
        if (path.EndsWith(".mp3") || path.EndsWith(".wav") || path.EndsWith(".ogg"))
        {
            var one = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            return one != null ? new[] { one } : new AudioClip[0];
        }
        if (!AssetDatabase.IsValidFolder(path)) return new AudioClip[0];
        return AssetDatabase.FindAssets("t:AudioClip", new[] { path })
            .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(c => c != null)
            .OrderBy(c => c.name, System.StringComparer.Ordinal)
            .ToArray();
    }

    static bool Assign(SerializedObject so, string field, AudioClip[] clips)
    {
        var prop = so.FindProperty(field);
        if (prop == null || clips.Length == 0) return false;
        bool same = prop.arraySize == clips.Length;
        for (int i = 0; same && i < clips.Length; i++) same = prop.GetArrayElementAtIndex(i).objectReferenceValue == clips[i];
        if (same) return false;
        prop.arraySize = clips.Length;
        for (int i = 0; i < clips.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        return true;
    }

    static void SetupShoot()
    {
        var clips = Clips($"{AudioDir}/Shoot");
        if (clips.Length == 0 || AssetDatabase.LoadAssetAtPath<GameObject>(TankPrefab) == null) return;

        var root = PrefabUtility.LoadPrefabContents(TankPrefab);
        try
        {
            var turret = root.GetComponentInChildren<TankTurret>(true);
            if (turret == null) return;
            var so = new SerializedObject(turret);
            if (!Assign(so, "shootClips", clips)) return;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, TankPrefab);
            Debug.Log($"Assigned {clips.Length} shoot sound(s) to the Tank prefab.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void SetupBank()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        var bank = AssetDatabase.LoadAssetAtPath<SfxBank>(BankPath);
        if (bank == null)
        {
            bank = ScriptableObject.CreateInstance<SfxBank>();
            AssetDatabase.CreateAsset(bank, BankPath);
        }

        var so = new SerializedObject(bank);
        bool changed = false;
        changed |= Assign(so, "charge", Clips($"{AudioDir}/ChargeShot"));
        changed |= Assign(so, "dash", Clips($"{AudioDir}/Dash"));
        changed |= Assign(so, "hitWall", Clips($"{AudioDir}/Hit Wall"));
        changed |= Assign(so, "bounce", Clips($"{AudioDir}/BulletBounce"));
        changed |= Assign(so, "boxHit", Clips($"{AudioDir}/BoxHit.mp3"));
        changed |= Assign(so, "cardHover", Clips($"{AudioDir}/CardHover.mp3"));
        changed |= Assign(so, "cardSelect", Clips($"{AudioDir}/CardSelect.mp3"));
        changed |= Assign(so, "teleport", Clips($"{AudioDir}/Teleport.mp3"));
        changed |= Assign(so, "drumRoll", Clips($"{AudioDir}/DrumRoll.mp3"));
        changed |= Assign(so, "victory", Clips($"{AudioDir}/Victory.mp3"));
        changed |= Assign(so, "explosion", Clips($"{AudioDir}/Explosion.mp3"));
        changed |= Assign(so, "tankHit", Clips($"{AudioDir}/TankHit.mp3"));
        changed |= Assign(so, "boxBreak", Clips($"{AudioDir}/BoxBreak.mp3"));
        changed |= Assign(so, "click", Clips($"{AudioDir}/Click.mp3"));
        changed |= Assign(so, "back", Clips($"{AudioDir}/Back.mp3"));
        changed |= Assign(so, "countdown", Clips($"{AudioDir}/Countdown"));          // 1,2,3 = the 3-2-1 ticks, 4 = GO
        changed |= Assign(so, "minePlace", Clips($"{AudioDir}/LandMinePlace"));
        changed |= Assign(so, "roundWin", Clips($"{AudioDir}/Round Win.mp3"));
        changed |= Assign(so, "roundLose", Clips($"{AudioDir}/RoundLose.mp3"));
        changed |= Assign(so, "shieldBlock", Clips($"{AudioDir}/ShieldBlock.mp3"));
        changed |= Assign(so, "stamp", Clips($"{AudioDir}/Stamp.mp3"));
        changed |= Assign(so, "tankMove", Clips($"{AudioDir}/TankMove.mp3"));
        changed |= Assign(so, "laserLoop", Clips($"{AudioDir}/LaserLoop.wav"));
        changed |= Assign(so, "music", Clips($"{AudioDir}/MusicTrack1.mp3"));       // in-game
        changed |= Assign(so, "menuMusic", Clips($"{AudioDir}/MusicTrack2.mp3"));   // main menu and lobby
        if (!changed) return;

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        Debug.Log("Updated Assets/Resources/SfxBank.asset with the sound clips.");
    }
}
