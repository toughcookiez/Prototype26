using UnityEngine;

/// Conveyor belt (Industrial). Position = centre, scale = size; pushes tanks along "direction".
public class LevelBelt : LevelPart
{
    public Vector2 direction = Vector2.right;
    protected override Color GizmoColor => new Color(0.85f, 0.65f, 0.15f);

    protected override void DrawExtra(Vector3 p, Vector3 s)
    {
        var d = (Vector3)direction.normalized;
        if (d == Vector3.zero) return;
        float len = Mathf.Min(s.x, s.y) * 0.4f;
        var tip = p + d * len;
        var side = new Vector3(-d.y, d.x, 0f) * len * 0.5f;
        Gizmos.DrawLine(p - d * len, tip);
        Gizmos.DrawLine(tip, tip - d * len * 0.5f + side);
        Gizmos.DrawLine(tip, tip - d * len * 0.5f - side);
    }
}
