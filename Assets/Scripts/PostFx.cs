using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Global post-processing, built in code: bloom (makes bullets, sparks and effects glow), a vignette,
/// a touch of contrast/saturation, and a brief chromatic-aberration kick when a tank is hit.
/// Creates itself when the game starts, so nothing needs to be set up in the scene.
public class PostFx : MonoBehaviour
{
    public static PostFx Instance { get; private set; }

    ChromaticAberration chroma;
    float kick;   // current hit-flash amount, decays to 0

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<PostFx>() != null) return;
        new GameObject("Post Processing").AddComponent<PostFx>();
    }

    void Awake()
    {
        Instance = this;

        // Camera must have post-processing switched on
        var cam = Camera.main;
        if (cam != null) cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        var bloom = profile.Add<Bloom>();
        bloom.threshold.Override(0.95f);     // only the brightest stuff glows
        bloom.intensity.Override(0.4f);
        bloom.scatter.Override(0.45f);
        bloom.tint.Override(new Color(1f, 0.95f, 0.85f));

        var vignette = profile.Add<Vignette>();
        vignette.intensity.Override(0.12f);   // very light, just to soften the corners
        vignette.smoothness.Override(0.6f);
        vignette.color.Override(Color.black);

        var grade = profile.Add<ColorAdjustments>();
        grade.postExposure.Override(0.55f);   // overall brightness
        grade.contrast.Override(0f);
        grade.saturation.Override(10f);

        chroma = profile.Add<ChromaticAberration>();
        chroma.intensity.Override(0f);

        var volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10;
        volume.sharedProfile = profile;
    }

    void Update()
    {
        if (chroma == null) return;
        kick = Mathf.MoveTowards(kick, 0f, 3f * Time.unscaledDeltaTime);
        chroma.intensity.value = kick;
    }

    /// A quick colour-fringing flash on impact (0..1).
    public static void Hit(float strength)
    {
        if (Instance != null) Instance.kick = Mathf.Max(Instance.kick, Mathf.Clamp01(strength));
    }
}
