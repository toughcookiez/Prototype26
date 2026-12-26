using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Tools > Trailer > ...
/// Makes the trailer scenes from SampleScene (so the camera and 2D light setup match the game), removes the network/arena
/// objects and adds the director component. Safe to run again: it never overwrites a scene that already exists.
public static class TrailerSceneSetup
{
    const string Source = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Trailer/Create Cold Open Scene")]
    public static void CreateColdOpen() =>
        Create("Assets/Scenes/TrailerColdOpen.unity", "Trailer Cold Open", typeof(TrailerColdOpen), "Press Play. R replays; timings are fields on the 'Trailer Cold Open' object.");

    [MenuItem("Tools/Trailer/Create Infinite Loading Scene")]
    public static void CreateInfiniteLoading() =>
        Create("Assets/Scenes/InfiniteLoading.unity", "Infinite Loading Screen", typeof(InfiniteLoadingScreen), "Press Play. Dot speed, text and colours are fields on the 'Infinite Loading Screen' object.");

    static void Create(string target, string objectName, System.Type director, string doneMessage)
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Exit Play mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(target) != null)
        {
            EditorSceneManager.OpenScene(target);
            Debug.Log(target + " already exists; opened it.");
            return;
        }

        if (!AssetDatabase.CopyAsset(Source, target)) { Debug.LogError("Could not copy " + Source); return; }
        var scene = EditorSceneManager.OpenScene(target);

        // Keep only the camera and the 2D light; everything else (walls, NetworkManager, MatchManager...) goes
        foreach (var root in scene.GetRootGameObjects())
        {
            bool keep = root.GetComponentInChildren<Camera>(true) != null || root.GetComponentInChildren<Light2D>(true) != null;
            if (!keep) Object.DestroyImmediate(root);
        }

        var go = new GameObject(objectName);
        go.AddComponent(director);

        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = go;
        Debug.Log("Created " + target + ". " + doneMessage);
    }
}
