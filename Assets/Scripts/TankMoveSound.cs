using UnityEngine;

/// The tank's engine/tread loop. Works out how fast the tank is really moving (from its position, so it is the same on the
/// owner's screen and the opponent's), fades the loop in and out with that speed, and raises the pitch as it gets faster:
/// a slow rumble when crawling, a higher whine when driving, higher still while dashing.
/// Added to every tank by TankController, and to the puppet tanks in the trailer scene.
public class TankMoveSound : MonoBehaviour
{
    const float MaxVolume = 0.2f;
    const float FullVolumeSpeed = 1.5f;   // units/second at which the loop reaches full volume
    const float MaxSpeed = 11f;           // a dash (pitch tops out here)
    const float MinPitch = 0.75f, MaxPitch = 1.5f;
    const float RiseSmoothing = 10f;      // higher = follows speeding up faster
    const float FallSmoothing = 40f;      // slowing down / stopping is followed much faster, so the loop cuts off promptly
    const float StopSpeed = 0.15f;        // below this the tank counts as stopped
    const float FadeInSeconds = 0.08f, FadeOutSeconds = 0.25f;   // the loop fades quickly instead of cutting on/off when the tank starts/stops

    AudioSource src;
    TankHealth health;
    Vector3 lastPos;
    float speed;      // smoothed units/second
    float volume;     // current (faded) volume of the loop
    float pitch = MinPitch;
    bool started;
    bool manual;      // a script is telling us the speed (trailer), instead of us measuring it
    float manualSpeed;

    /// Scripted tanks (the trailer) know exactly when a move starts and ends, so they set the speed directly: no measuring, no lag.
    public void Drive(float unitsPerSecond) { manual = true; manualSpeed = unitsPerSecond; }

    void Awake()
    {
        health = GetComponent<TankHealth>();
        lastPos = transform.position;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (manual) speed = manualSpeed;
        else
        {
            // Measured speed. A teleport (portal) would read as a huge spike, so cap it.
            float raw = Mathf.Min((transform.position - lastPos).magnitude / dt, MaxSpeed * 1.2f);
            float k = raw < speed ? FallSmoothing : RiseSmoothing;
            speed = Mathf.Lerp(speed, raw, 1f - Mathf.Exp(-k * dt));
            if (raw < StopSpeed && speed < StopSpeed * 2f) speed = 0f;
        }
        lastPos = transform.position;

        bool alive = health == null || health.IsAlive;
        float target = alive ? Mathf.Clamp01(speed / FullVolumeSpeed) * MaxVolume * GameAudio.Sfx : 0f;
        float full = MaxVolume * Mathf.Max(0.0001f, GameAudio.Sfx);
        volume = target > volume
            ? Mathf.MoveTowards(volume, target, full / FadeInSeconds * dt)
            : Mathf.MoveTowards(volume, target, full / FadeOutSeconds * dt);   // stopping: a quick fade, not a hard cut
        if (target > 0.001f) pitch = Mathf.Lerp(MinPitch, MaxPitch, Mathf.Clamp01(speed / MaxSpeed));   // (the pitch holds while fading out)

        if (volume < 0.003f)
        {
            if (src != null && src.isPlaying) src.Pause();
            return;
        }

        if (src == null)
        {
            var clip = LoopFor(Sfx.Pick(Sfx.Bank != null ? Sfx.Bank.tankMove : null));
            if (clip == null) return;   // not decoded yet: try again next frame
            src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
        }

        src.volume = volume;
        src.pitch = pitch;
        if (!src.isPlaying)
        {
            if (!started) src.time = Random.value * src.clip.length;   // (random start: two tanks shouldn't phase in lock-step)
            started = true;
            src.UnPause();
            if (!src.isPlaying) src.Play();
        }
    }

    // ---- Seamless loop ----
    // MP3s carry encoder padding (a little silence) at both ends, so looping the file directly clicks or gaps.
    // Build a loop-safe copy once: trim the silent ends, then crossfade the tail into the head.
    static AudioClip loopSource, loopClip;
    const float CrossfadeSeconds = 0.2f;
    const float SilenceThreshold = 0.003f;

    static AudioClip LoopFor(AudioClip clip)
    {
        if (clip == null) return null;
        if (loopClip != null && loopSource == clip) return loopClip;

        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        if (clip.loadState != AudioDataLoadState.Loaded) return clip.loadState == AudioDataLoadState.Failed ? clip : null;

        int ch = clip.channels, n = clip.samples;
        var data = new float[n * ch];
        if (!clip.GetData(data, 0)) return clip;   // can't read it: fall back to the plain clip

        float Level(int frame) { float m = 0f; for (int c = 0; c < ch; c++) m = Mathf.Max(m, Mathf.Abs(data[frame * ch + c])); return m; }
        int start = 0, end = n;
        while (start < end - 1 && Level(start) < SilenceThreshold) start++;
        while (end > start + 1 && Level(end - 1) < SilenceThreshold) end--;

        int len = end - start;
        int fade = Mathf.Min(Mathf.RoundToInt(clip.frequency * CrossfadeSeconds), len / 3);
        int outLen = len - fade;
        if (fade < 1 || outLen < 1) return clip;

        var o = new float[outLen * ch];
        for (int i = 0; i < outLen; i++)
            for (int c = 0; c < ch; c++)
            {
                float head = data[(start + i) * ch + c];
                if (i >= fade) { o[i * ch + c] = head; continue; }
                float tail = data[(start + len - fade + i) * ch + c];   // the clip's last `fade` frames fade out as its first `fade` frames fade in
                float t = (i + 0.5f) / fade;
                o[i * ch + c] = tail * Mathf.Cos(t * Mathf.PI * 0.5f) + head * Mathf.Sin(t * Mathf.PI * 0.5f);
            }

        loopClip = AudioClip.Create(clip.name + " (loop)", outLen, ch, clip.frequency, false);
        loopClip.SetData(o, 0);
        loopSource = clip;
        return loopClip;
    }
}
