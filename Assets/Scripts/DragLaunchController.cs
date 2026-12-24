using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// Slingshot movement: press on the player, drag AWAY from where you want to go, release to launch.
/// While dragging, a line runs from the player to the cursor, coloured by launch strength.
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class DragLaunchController : MonoBehaviour
{
    [Header("Launch")]
    [SerializeField] float maxDragDistance = 3f;
    [SerializeField] float minDragDistance = 0.3f;
    [SerializeField] float launchSpeed = 14f;      // speed at full drag
    [SerializeField] bool canLaunchWhileMoving = true;

    [Header("Movement")]
    [SerializeField] float drag = 1.5f;

    [Header("Drag line")]
    [SerializeField, Range(0.2f, 1.2f)] float startWidthScale = 1f;   // width at the player, as a fraction of the player's size
    [SerializeField] float endWidth = 0.04f;                           // width at the cursor
    [SerializeField] Gradient strengthColors = DefaultStrengthGradient();   // 0 = weak, 1 = full power

    [Header("Trail (after launch)")]
    [SerializeField] float trailSpacing = 0.35f;       // world distance between afterimages
    [SerializeField] float trailLifetime = 0.45f;
    [SerializeField, Range(0f, 1f)] float trailStartAlpha = 0.55f;
    [SerializeField] float trailMinSpeed = 1.5f;       // no trail below this speed

    Rigidbody2D rb;
    Collider2D col;
    SpriteRenderer body;
    LineRenderer dragLine;
    bool dragging;
    Vector2 pull;            // launch direction * distance (cursor -> player)

    class Ghost { public SpriteRenderer sr; public float age; }
    readonly List<Ghost> ghosts = new();
    readonly Stack<SpriteRenderer> pool = new();
    Vector2 lastGhostPos;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        rb.gravityScale = 0f;
        rb.linearDamping = drag;
        rb.freezeRotation = true;

        body = GetComponent<SpriteRenderer>();
        BuildLine();
        lastGhostPos = rb.position;
    }

    void BuildLine()
    {
        var go = new GameObject("DragLine");
        go.transform.SetParent(transform, false);
        dragLine = go.AddComponent<LineRenderer>();
        dragLine.useWorldSpace = true;
        dragLine.positionCount = 2;
        dragLine.material = new Material(Shader.Find("Sprites/Default"));
        dragLine.sortingOrder = body.sortingOrder - 1;
        dragLine.numCapVertices = 6;
        dragLine.enabled = false;
    }

    static Gradient DefaultStrengthGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] {
                new GradientColorKey(new Color(0.3f, 0.9f, 0.4f), 0f),    // green: weak
                new GradientColorKey(new Color(1f, 0.9f, 0.2f), 0.5f),    // yellow
                new GradientColorKey(new Color(1f, 0.25f, 0.2f), 1f) },   // red: max
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    void Update()
    {
        UpdateTrail();
        HandleInput();
    }

    void UpdateTrail()
    {
        // Fade and recycle existing afterimages
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            var g = ghosts[i];
            g.age += Time.deltaTime;
            float k = g.age / trailLifetime;
            if (k >= 1f)
            {
                g.sr.enabled = false;
                pool.Push(g.sr);
                ghosts.RemoveAt(i);
                continue;
            }
            var c = body.color;
            g.sr.color = new Color(c.r, c.g, c.b, trailStartAlpha * (1f - k));
        }

        // Drop a new afterimage each time we've travelled far enough
        if (rb.linearVelocity.magnitude >= trailMinSpeed &&
            Vector2.Distance(rb.position, lastGhostPos) >= trailSpacing)
        {
            SpawnGhost();
            lastGhostPos = rb.position;
        }
        else if (rb.linearVelocity.magnitude < trailMinSpeed)
        {
            lastGhostPos = rb.position;
        }
    }

    void SpawnGhost()
    {
        SpriteRenderer sr;
        if (pool.Count > 0) sr = pool.Pop();
        else
        {
            var go = new GameObject("Trail Ghost");   // unparented so it stays where it was left
            sr = go.AddComponent<SpriteRenderer>();
        }
        sr.sprite = body.sprite;
        sr.sortingOrder = body.sortingOrder - 1;
        sr.transform.SetPositionAndRotation(transform.position, transform.rotation);
        sr.transform.localScale = transform.lossyScale;
        sr.enabled = true;
        ghosts.Add(new Ghost { sr = sr, age = 0f });
    }

    void OnDestroy()
    {
        foreach (var g in ghosts) if (g.sr != null) Destroy(g.sr.gameObject);
        foreach (var sr in pool) if (sr != null) Destroy(sr.gameObject);
    }

    void HandleInput()
    {
        var mouse = Mouse.current;
        if (mouse == null || Camera.main == null) return;

        Vector2 mouseWorld = Camera.main.ScreenToWorldPoint(mouse.position.ReadValue());

        if (!dragging)
        {
            if (mouse.leftButton.wasPressedThisFrame && col.OverlapPoint(mouseWorld)
                && (canLaunchWhileMoving || rb.linearVelocity.sqrMagnitude < 0.01f))
                dragging = true;
            return;
        }

        pull = Vector2.ClampMagnitude(rb.position - mouseWorld, maxDragDistance);
        bool valid = pull.magnitude >= minDragDistance;

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (valid) rb.linearVelocity = pull.normalized * (launchSpeed * Mathf.Clamp01(pull.magnitude / maxDragDistance));
            dragging = false;
            SetVisuals(false);
            return;
        }

        UpdateLine(valid);
    }

    void UpdateLine(bool valid)
    {
        float power = Mathf.Clamp01(pull.magnitude / maxDragDistance);
        Color c = strengthColors.Evaluate(power);
        if (!valid) c = new Color(0.6f, 0.6f, 0.6f, 0.4f);   // grey = too weak to launch

        dragLine.enabled = true;
        dragLine.SetPosition(0, rb.position);
        dragLine.SetPosition(1, rb.position - pull);          // cursor position (clamped to max drag)
        dragLine.startColor = dragLine.endColor = c;
        // Starts as wide as the player and tapers to a point-ish at the cursor.
        float startW = body.bounds.size.y * startWidthScale;
        dragLine.widthCurve = new AnimationCurve(new Keyframe(0f, startW), new Keyframe(1f, endWidth));
    }

    void SetVisuals(bool on)
    {
        dragLine.enabled = on;
    }
}
