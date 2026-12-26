using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Tools > Trailer > Create Cold Open Scene
/// Makes Assets/Scenes/TrailerColdOpen.unity from SampleScene (so the camera and 2D light setup match the game),
/// removes the network/arena objects and adds the TrailerColdOpen director. Safe to run again: it never overwrites the scene.
public static class TrailerSceneSetup
{
    const string Source = "Assets/Scenes/SampleScene.unity";
    const string Target = "Assets/Scenes/TrailerColdOpen.unity";

    [MenuItem("Tools/Trailer/Create Cold Open Scene")]
    public static void Create()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Exit Play mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Target) != null)
        {
            EditorSceneManager.OpenScene(Target);
            Debug.Log("TrailerColdOpen scene already exists; opened it. Press Play (R replays).");
            return;
        }

        if (!AssetDatabase.CopyAsset(Source, Target)) { Debug.LogError("Could not copy " + Source); return; }
        var scene = EditorSceneManager.OpenScene(Target);

        // Keep only the camera and the 2D light; everything else (walls, NetworkManager, MatchManager...) goes
        foreach (var root in scene.GetRootGameObjects())
        {
            bool keep = root.GetComponentInChildren<Camera>(true) != null || root.GetComponentInChildren<Light2D>(true) != null;
            if (!keep) Object.DestroyImmediate(root);
        }

        var director = new GameObject("Trailer Cold Open");
        director.AddComponent<TrailerColdOpen>();

        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = director;
        Debug.Log("Created " + Target + ". Press Play. R replays; timings are fields on the 'Trailer Cold Open' object.");
    }
}
