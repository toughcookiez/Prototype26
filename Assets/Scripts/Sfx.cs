using UnityEngine;

/// Plays one-shot sound effects from anywhere. Every sound is plain 2D, so both players hear everything.
public static class Sfx
{
    // Per-sound loudness (all scaled by Master)
    const float Master = 1f;
    const float DashVol = 0.35f, BounceVol = 0.9f, HitWallVol = 0.4f, ExplosionVol = 0.6f, TankHitVol = 0.85f;
    const float BouncePitch = 1.25f;   // >1 = faster (and slightly higher)
    public const float ChargeVol = 0.8f;

    static SfxBank bank;
    static AudioSource[] pool;
    static int next;
    static readonly System.Collections.Generic.Dictionary<AudioClip[], int> last = new System.Collections.Generic.Dictionary<AudioClip[], int>();

    public static SfxBank Bank
    {
        get
        {
            if (bank == null) bank = Resources.Load<SfxBank>("SfxBank");
            return bank;
        }
    }

    public static void Dash() => Play(Bank != null ? Bank.dash : null, DashVol, 0.08f);
    public static void Bounce() => Play(Bank != null ? Bank.bounce : null, BounceVol, 0.1f, BouncePitch);
    public static void HitWall() => Play(Bank != null ? Bank.hitWall : null, HitWallVol, 0.08f);
    public static void Explosion(float volumeScale = 1f) => Play(Bank != null ? Bank.explosion : null, ExplosionVol * volumeScale, 0.06f);
    public static void BoxHit() => Play(Bank != null ? Bank.boxHit : null, 1f, 0.08f, 1.3f, 0.08f);   // last value skips the 0.08s of silence at the start of the clip
    public static void Teleport() => Play(Bank != null ? Bank.teleport : null, 0.5f, 0.06f);
    public static void Victory() => Play(Bank != null ? Bank.victory : null, 0.8f, 0f);

    public static void CardSelect() => Play(Bank != null ? Bank.cardSelect : null, 0.7f, 0.02f);
    public static void Stamp() => Play(Bank != null ? Bank.stamp : null, 0.8f, 0.03f);
    public static void BoxBreak() => Play(Bank != null ? Bank.boxBreak : null, 0.7f, 0.06f);
    public static void Click() => Play(Bank != null ? Bank.click : null, 0.6f, 0.02f);
    public static void Back() => Play(Bank != null ? Bank.back : null, 1f, 0.02f);
    public static void MinePlace() => Play(Bank != null ? Bank.minePlace : null, 0.5f, 0.04f);
    public static void ShieldBlock() => Play(Bank != null ? Bank.shieldBlock : null, 0.7f, 0.05f);
    public static void RoundWin() => Play(Bank != null ? Bank.roundWin : null, 0.8f, 0f);
    public static void RoundLose() => Play(Bank != null ? Bank.roundLose : null, 0.8f, 0f);

    /// Lobby countdown: n = 3, 2, 1 plays the first three clips in order; n = 0 plays the last one (GO).
    public static void Countdown(int n)
    {
        var clips = Bank != null ? Bank.countdown : null;
        if (clips == null || clips.Length == 0) return;
        int i = n > 0 ? Mathf.Min(3 - n, clips.Length - 1) : clips.Length - 1;
        Play(new[] { clips[i] }, 0.7f, 0f);
    }

    /// Plays the drum roll and returns how long it lasts in seconds (0 if there is no clip).
    public static float DrumRoll()
    {
        var clips = Bank != null ? Bank.drumRoll : null;
        var clip = Pick(clips);
        if (clip == null) return 0f;
        Play(clips, 0.7f, 0f);
        return clip.length;
    }

    public static void CardHover() => Play(Bank != null ? Bank.cardHover : null, 0.4f, 0.04f);
    public static void TankHit(bool died) => Play(Bank != null ? Bank.tankHit : null, TankHitVol * (died ? 1.2f : 1f), 0.06f);

    /// A random clip from the list, never the same one twice in a row.
    public static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        int i = Random.Range(0, clips.Length);
        if (clips.Length > 1 && last.TryGetValue(clips, out int prev) && i == prev) i = (i + 1) % clips.Length;
        last[clips] = i;
        return clips[i];
    }

    static void Play(AudioClip[] clips, float volume, float pitchVariation, float pitch = 1f, float skip = 0f)
    {
        var clip = Pick(clips);
        if (clip == null) return;

        if (pool == null || pool[0] == null)
        {
            var go = new GameObject("Sfx");
            Object.DontDestroyOnLoad(go);
            pool = new AudioSource[8];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = go.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].spatialBlend = 0f;
            }
        }

        // Each source has its own pitch, so overlapping sounds don't disturb each other
        var src = pool[next];
        next = (next + 1) % pool.Length;
        src.pitch = pitch + Random.Range(-pitchVariation, pitchVariation);
        if (skip > 0f && skip < clip.length)
        {
            // PlayOneShot can't start part-way in, so play the clip normally from the offset (volume goes on the source)
            src.clip = clip;
            src.volume = volume * Master * GameAudio.Sfx;
            src.time = skip;
            src.Play();
            return;
        }
        src.volume = 1f;
        src.PlayOneShot(clip, volume * Master * GameAudio.Sfx);
    }
}
