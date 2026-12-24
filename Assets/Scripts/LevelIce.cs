using UnityEngine;

/// Slippery ice patch (Ice). Position = centre, scale = size.
public class LevelIce : LevelPart
{
    protected override Color GizmoColor => new Color(0.55f, 0.85f, 1f);
}
