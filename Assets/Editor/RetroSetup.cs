using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Adds the Retro full-screen pass to the 2D renderer (once), with a material for Hidden/Retro.
/// Runs automatically after scripts compile; also available as Tools/Setup Retro Look.
[InitializeOnLoad]
public static class RetroSetup
{
    const string RendererPath = "Assets/Settings/Renderer2D.asset";
    const string MaterialPath = "Assets/Settings/RetroFullscreen.mat";

    static RetroSetup() => EditorApplication.delayCall += Run;

    [MenuItem("Tools/Setup Retro Look")]
    static void Run()
    {
        var shader = Shader.Find("Hidden/Retro");
        var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
        if (shader == null || renderer == null) return;

        foreach (var f in renderer.rendererFeatures)
            if (f is FullScreenPassRendererFeature) return;   // already set up

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(shader) { name = "RetroFullscreen" };
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }

        var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
        feature.name = "Retro Look";
        feature.passMaterial = mat;
        feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;   // before bloom, so neon edges glow
        feature.fetchColorBuffer = true;
        feature.requirements = ScriptableRenderPassInput.None;

        AssetDatabase.AddObjectToAsset(feature, renderer);

        var so = new SerializedObject(renderer);
        var features = so.FindProperty("m_RendererFeatures");
        var map = so.FindProperty("m_RendererFeatureMap");
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

        features.arraySize++;
        features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
        map.arraySize++;
        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(renderer);
        AssetDatabase.SaveAssets();
        Debug.Log("Retro look added to Renderer2D. Press F2 in play mode to toggle it.");
    }
}
