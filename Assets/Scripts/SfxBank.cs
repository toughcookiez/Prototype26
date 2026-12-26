using UnityEngine;

/// Holds the sound-effect clips (filled automatically from Assets/Audio by Editor/SoundSetup).
[CreateAssetMenu(fileName = "SfxBank", menuName = "Sfx Bank")]
public class SfxBank : ScriptableObject
{
    public AudioClip[] charge, dash, bounce, hitWall, explosion, tankHit, music, menuMusic, boxHit, cardHover, cardSelect, teleport, drumRoll, victory,
        boxBreak, click, back, countdown, minePlace, roundWin, roundLose, shieldBlock, stamp, tankMove, laserLoop;
}
