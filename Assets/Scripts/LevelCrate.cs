using UnityEngine;

/// Destructible crate (Desert). Position = centre, scale = size (normally 1.2 x 1.2).
public class LevelCrate : LevelPart
{
    protected override Color GizmoColor => new Color(0.65f, 0.42f, 0.18f);
}
