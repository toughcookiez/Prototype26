using UnityEngine;

/// Solid obstacle (a box with a collider at runtime). Position = centre, scale = size.
public class LevelWall : LevelPart
{
    protected override Color GizmoColor => new Color(0.25f, 0.27f, 0.32f);
}
