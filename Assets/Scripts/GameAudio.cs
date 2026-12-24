using UnityEngine;

/// The player's volume settings (set in the options menu, remembered between sessions).
public static class GameAudio
{
    static float music = -1f, sfx = -1f;

    public static float Music
    {
        get { if (music < 0f) music = PlayerPrefs.GetFloat("vol_music", 1f); return music; }
        set { music = Mathf.Clamp01(value); PlayerPrefs.SetFloat("vol_music", music); }
    }

    public static float Sfx
    {
        get { if (sfx < 0f) sfx = PlayerPrefs.GetFloat("vol_sfx", 1f); return sfx; }
        set { sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat("vol_sfx", sfx); }
    }
}
