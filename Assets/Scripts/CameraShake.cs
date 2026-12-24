using UnityEngine;

/// Tiny screen shake. Call CameraShake.Shake(strength, duration) from anywhere; the component is added to the main camera on demand.
public class CameraShake : MonoBehaviour
{
    static CameraShake instance;
    Vector3 basePos;
    float strength, duration, time;

    public static void Shake(float strength, float duration)
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (instance == null)
        {
            instance = cam.GetComponent<CameraShake>();
            if (instance == null) instance = cam.gameObject.AddComponent<CameraShake>();
            instance.basePos = cam.transform.position;
        }
        // Keep the strongest shake if several overlap
        if (strength >= instance.Remaining()) { instance.strength = strength; instance.duration = duration; instance.time = 0f; }
    }

    float Remaining() => time >= duration ? 0f : strength * (1f - time / duration);

    void LateUpdate()
    {
        if (time >= duration) { transform.position = basePos; return; }
        time += Time.unscaledDeltaTime;
        float f = Remaining();
        Vector2 off = Random.insideUnitCircle * f;
        transform.position = basePos + new Vector3(off.x, off.y, 0f);
    }
}
