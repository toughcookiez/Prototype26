using Unity.Netcode;
using UnityEngine;

/// Background music. Two tracks: one for the main menu and lobby, one for the game itself. They cross-fade when you move
/// between them. While upgrade cards are being picked the game track is muffled (low-pass filter + a bit quieter).
/// Creates itself at startup; the tracks come from the SfxBank.
public class MusicPlayer : MonoBehaviour
{
    const float GameVolume = 0.15f;
    const float MuffledVolume = 0.1f;
    const float MenuVolume = 0.3f;
    const float OpenCutoff = 22000f;
    const float MuffledCutoff = 600f;
    const float Speed = 4f;       // how quickly the game track muffles
    const float FadeTime = 1.2f;  // cross-fade between menu and game music

    AudioSource game, menu;
    AudioLowPassFilter filter;    // on the game track only
    float muffle;                 // 0 = clear, 1 = muffled
    float menuMix;                // 1 = menu music, 0 = game music
    float duck;                   // 1 while the lobby countdown is running
    float silence;                // 1 on the game over screen (no music at all)
    const float CountdownLevel = 0.3f;   // menu music volume during the countdown (fraction of normal)
    float intro = 1f;             // 1 while the Qubit splash is showing (no music yet), then fades to 0
    const float IntroFadeSpeed = 1.2f;   // how quickly the music fades in once the splash is gone
    bool wasChoosing;

    static MusicPlayer active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (active != null || FindFirstObjectByType<MusicPlayer>() != null) return;
        new GameObject("Music").AddComponent<MusicPlayer>();
    }

    void Awake()
    {
        // Only ever one music player (also covers Enter Play Mode options that skip domain/scene reloads)
        if (active != null && active != this) { Destroy(gameObject); return; }
        active = this;
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy() { if (active == this) active = null; }

    void Start()
    {
        if (active != this) return;
        var bank = Sfx.Bank;
        if (bank == null) return;

        // Each track gets its own child object, so the low-pass filter only touches the game music
        if (bank.music != null && bank.music.Length > 0)
        {
            var go = new GameObject("Game Music");
            go.transform.SetParent(transform, false);
            game = Setup(go, bank.music[0]);
            filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = OpenCutoff;
        }
        if (bank.menuMusic != null && bank.menuMusic.Length > 0)
        {
            var go = new GameObject("Menu Music");
            go.transform.SetParent(transform, false);
            menu = Setup(go, bank.menuMusic[0]);
        }
        menuMix = 1f;
    }

    static AudioSource Setup(GameObject go, AudioClip clip)
    {
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = 0f;
        return src;
    }

    void Update()
    {
        if (game == null && menu == null) return;

        // Menu music on the main menu and in the lobby, game music once the match is running
        var nm = NetworkManager.Singleton;
        bool inMenu = nm == null || (!nm.IsClient && !nm.IsServer) || MainMenuUI.InMenuFlow;   // switches to the game track as the start transition begins
        menuMix = Mathf.MoveTowards(menuMix, inMenu ? 1f : 0f, Time.unscaledDeltaTime / FadeTime);

        // With two windows on one PC (runInBackground is on) both would play the track slightly out of sync, which sounds
        // muddy. Only the window you're using plays music.
        bool mute = !Application.isFocused;

        // Turn the music down during the lobby's 3-2-1 so the countdown stands out
        bool counting = (MatchManager.Instance != null && MatchManager.Instance.Countdown.Value > 0);
        duck = Mathf.MoveTowards(duck, counting ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        silence = Mathf.MoveTowards(silence, MainMenuUI.GameOverOpen ? 1f : 0f, Time.unscaledDeltaTime * 3f);
        intro = Mathf.MoveTowards(intro, QubitSplash.Active ? 1f : 0f, Time.unscaledDeltaTime * IntroFadeSpeed);   // music waits for the splash

        if (menu != null)
        {
            menu.mute = mute;
            menu.volume = MenuVolume * menuMix * Mathf.Lerp(1f, CountdownLevel, duck) * (1f - silence) * (1f - intro);
            Drive(menu);   // (the options volume is applied inside Drive, after the on/off decision)
        }

        if (game != null)
        {
            var mm = MatchManager.Instance;
            bool choosing = mm != null && (mm.Picking.Value || (mm.CurrentOffer != null && mm.CurrentOffer.Length > 0));
            if (choosing != wasChoosing) { wasChoosing = choosing; Debug.Log($"[Music] muffle {(choosing ? "ON" : "OFF")}"); }
            muffle = Mathf.MoveTowards(muffle, choosing ? 1f : 0f, Speed * 0.25f * Time.unscaledDeltaTime);

            // Interpolate the cutoff on a log scale so the sweep sounds even
            filter.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(OpenCutoff), Mathf.Log(MuffledCutoff), muffle));
            game.mute = mute;
            game.volume = Mathf.Lerp(GameVolume, MuffledVolume, muffle) * (1f - menuMix) * (1f - silence) * (1f - intro);
            Drive(game);
        }
    }

    // A track only plays while it is audible, so the game music starts from the beginning when a match starts.
    // The player's music volume is applied after that decision, so 0% only silences the track (it keeps playing).
    static void Drive(AudioSource src)
    {
        float wanted = src.volume;
        if (wanted > 0.0001f) { if (!src.isPlaying) src.Play(); }
        else if (src.isPlaying) src.Stop();
        src.volume = wanted * GameAudio.Music;
    }
}
