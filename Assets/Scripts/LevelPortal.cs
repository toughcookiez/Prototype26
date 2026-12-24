using UnityEngine;

/// One end of a portal pair (Castle). Use exactly two per level: the first in the hierarchy is blue, the second orange.
public class LevelPortal : MonoBehaviour
{
    void OnDrawGizmos()
    {
        var layout = GetComponentInParent<LevelLayout>();
        var all = layout != null ? layout.GetComponentsInChildren<LevelPortal>() : null;
        bool first = all == null || all.Length == 0 || all[0] == this;
        Gizmos.color = first ? new Color(0.35f, 0.75f, 1f) : new Color(1f, 0.6f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, 0.7f);
        Gizmos.DrawSphere(transform.position, 0.25f);
    }
}
