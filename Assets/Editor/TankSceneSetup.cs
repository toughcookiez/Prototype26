using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Converts the scene's Tank into a networked player prefab and adds NetworkManager + MatchManager.
/// Runs automatically if SampleScene has no "NetworkManager"; re-run via Tools/Setup Network Scene.
[InitializeOnLoad]
public static class TankSceneSetup
{
    const string PrefabDir = "Assets/Prefabs";
    const string TankPrefab = PrefabDir + "/Tank.prefab";

    static TankSceneSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.path.EndsWith("SampleScene.unity") && GameObject.Find("NetworkManager") == null)
                Setup();
        };
    }

    [MenuItem("Tools/Setup Network Scene")]
    public static void Setup()
    {
        // 1. Tank -> networked prefab
        GameObject prefab = null;
        var tank = GameObject.Find("Tank");
        if (tank != null)
        {
            Add<NetworkObject>(tank);
            var nt = Add<NetworkTransform>(tank);
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;   // each player drives their own tank
            Add<TankHealth>(tank);

            var tint = new System.Collections.Generic.List<SpriteRenderer>();
            AddSprite(tint, tank.transform.Find("Hull"));
            AddSprite(tint, tank.transform.Find("Turret/Turret Base"));
            var so = new SerializedObject(tank.GetComponent<TankController>());
            var prop = so.FindProperty("tintRenderers");
            prop.arraySize = tint.Count;
            for (int i = 0; i < tint.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = tint[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            System.IO.Directory.CreateDirectory(PrefabDir);
            prefab = PrefabUtility.SaveAsPrefabAsset(tank, TankPrefab);
            Object.DestroyImmediate(tank);   // players are spawned by NetworkManager instead
        }
        else prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TankPrefab);

        if (prefab == null) { Debug.LogError("No Tank in scene and no Tank prefab found. Run Tools/Setup Tank Scene first."); return; }

        // 2. NetworkManager
        var nmGo = new GameObject("NetworkManager");
        var transport = nmGo.AddComponent<UnityTransport>();
        var nm = nmGo.AddComponent<NetworkManager>();
        nm.NetworkConfig.NetworkTransport = transport;
        nm.NetworkConfig.PlayerPrefab = prefab;
        nmGo.AddComponent<NetworkUI>();

        // 3. MatchManager (scene-placed network object)
        var mmGo = new GameObject("MatchManager");
        mmGo.AddComponent<NetworkObject>();
        mmGo.AddComponent<MatchManager>();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Selection.activeGameObject = nmGo;
        Debug.Log("Network scene ready. Press Play, click Host. For a second player: build & run, or use a ParrelSync/Multiplayer Play Mode clone, then Join 127.0.0.1.");
    }

    static T Add<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    static void AddSprite(System.Collections.Generic.List<SpriteRenderer> list, Transform t)
    {
        if (t == null) return;
        var sr = t.GetComponent<SpriteRenderer>();
        if (sr != null) list.Add(sr);
    }
}
