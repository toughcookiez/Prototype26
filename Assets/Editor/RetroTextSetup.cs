using UnityEditor;
using UnityEngine;

/// Makes Assets/Resources/RetroText.mat (the UI/RetroText shader) once, so builds can load it with Resources.Load.
/// Runs automatically after scripts compile; also available as Tools/Setup Retro Text.
[InitializeOnLoad]
public static class RetroTextSetup
{
    const string MaterialPath = "Assets/Resources/RetroText.mat";

    static RetroTextSetup() => EditorApplication.delayCall += Run;

    [MenuItem("Tools/Setup Retro Text")]
    static void Run()
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;
        var shader = Shader.Find("UI/RetroText");
        if (shader == null) return;
        AssetDatabase.CreateAsset(new Material(shader) { name = "RetroText" }, MaterialPath);
        AssetDatabase.SaveAssets();
        Debug.Log("Created " + MaterialPath);
    }
}
