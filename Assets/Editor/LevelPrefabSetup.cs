using UnityEditor;
using UnityEngine;

/// Turns the built-in level layouts (Levels.Defaults) into editable prefabs in Assets/Resources/Levels.
/// Runs automatically when that folder has no level prefabs yet. It never overwrites prefabs you already have, so your
/// edits are safe. Use Tools > Regenerate Level Prefabs to throw your changes away and rebuild every level from scratch.
[InitializeOnLoad]
public static class LevelPrefabSetup
{
    const string Dir = "Assets/Resources/Levels";

    static LevelPrefabSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (HasLevelPrefabs()) return;
            Generate(false);
        };
    }

    static bool HasLevelPrefabs() =>
        AssetDatabase.IsValidFolder(Dir) && AssetDatabase.FindAssets("t:Prefab", new[] { Dir }).Length > 0;

    [MenuItem("Tools/Generate Level Prefabs")]
    public static void GenerateMissing() => Generate(false);

    [MenuItem("Tools/Regenerate Level Prefabs (overwrites edits)")]
    public static void Regenerate()
    {
        if (!EditorUtility.DisplayDialog("Regenerate level prefabs",
            "This rebuilds every built-in level and overwrites any changes you made to those prefabs. Continue?", "Regenerate", "Cancel")) return;
        Generate(true);
    }

    static void Generate(bool overwrite)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Resources", "Levels");

        var levels = Levels.Defaults();
        int made = 0;
        for (int i = 0; i < levels.Length; i++)
        {
            var level = levels[i];
            string path = $"{Dir}/{Levels.Biomes[level.biome].name} - {level.name}.prefab";
            if (!overwrite && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) continue;

            var root = new GameObject(level.name);
            var layout = root.AddComponent<LevelLayout>();
            layout.displayName = level.name;
            layout.biome = (BiomeId)level.biome;
            layout.order = i;

            foreach (var b in level.boxes) Part<LevelWall>(root, "Wall", b);
            foreach (var b in level.crates) Part<LevelCrate>(root, "Crate", b);
            foreach (var z in level.ice) Part<LevelIce>(root, "Ice", z);
            foreach (var belt in level.belts) Part<LevelBelt>(root, "Belt", belt.rect).direction = belt.dir;
            for (int p = 0; p < level.portals.Length; p++)
            {
                var go = new GameObject(p == 0 ? "Portal A" : "Portal B");
                go.transform.SetParent(root.transform, false);
                go.transform.position = level.portals[p];
                go.AddComponent<LevelPortal>();
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            made++;
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[Levels] Generated {made} level prefab(s) in {Dir}");
    }

    static T Part<T>(GameObject root, string name, Vector4 box) where T : Component
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.position = new Vector3(box.x, box.y, 0f);
        go.transform.localScale = new Vector3(box.z, box.w, 1f);
        return go.AddComponent<T>();
    }
}
