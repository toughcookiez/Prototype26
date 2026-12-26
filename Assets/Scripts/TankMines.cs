using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// Mines card: every dash drops a mine. Only Stats.maxMines can exist at once; placing another removes the oldest.
/// The server decides when an enemy trips one.
public class TankMines : NetworkBehaviour
{
    [SerializeField] float armTime = 0.6f;
    [SerializeField] float triggerRadius = 0.55f;
    [SerializeField] float blastRadius = 1.4f;
    [SerializeField] int damage = 2;

    TankHealth health;
    TankUpgrades upgrades;
    readonly Dictionary<int, Mine> mines = new Dictionary<int, Mine>();   // every client
    readonly List<int> order = new List<int>();                            // server only: mine ids, oldest first
    int nextId;                                                            // server only

    int MaxMines => upgrades != null ? upgrades.Stats.maxMines : 0;

    void Awake()
    {
        health = GetComponent<TankHealth>();
        upgrades = GetComponent<TankUpgrades>();
    }

    public override void OnNetworkDespawn() => DestroyAllMines();

    /// Owner: called by TankController at the start of each dash.
    public void DropMine(Vector2 position)
    {
        if (IsSpawned && IsOwner && MaxMines > 0) RequestMineRpc(position);
    }

    [Rpc(SendTo.Server)]
    void RequestMineRpc(Vector2 position)
    {
        if (MaxMines <= 0 || (health != null && !health.IsAlive)) return;

        // Over the limit: the oldest mine disappears to make room
        while (order.Count >= MaxMines)
        {
            int oldest = order[0];
            order.RemoveAt(0);
            RemoveMineRpc(oldest);
        }

        int id = nextId++;
        order.Add(id);
        PlaceMineRpc(id, position);
    }

    [Rpc(SendTo.Everyone)]
    void PlaceMineRpc(int id, Vector2 position)
    {
        mines[id] = Mine.Create(position, this, id, armTime, triggerRadius, IsServer);
        Sfx.MinePlace();
    }

    /// Quietly removes a mine (it was replaced by a newer one).
    [Rpc(SendTo.Everyone)]
    void RemoveMineRpc(int id)
    {
        if (!mines.TryGetValue(id, out var m)) return;
        if (m != null)
        {
            Fx.Burst(m.transform.position, 6, new Color(0.7f, 0.7f, 0.75f), 2f);
            Destroy(m.gameObject);
        }
        mines.Remove(id);
    }

    /// Server: a mine was tripped by an enemy.
    public void ServerDetonate(int id)
    {
        if (!IsServer || !mines.TryGetValue(id, out var mine)) return;
        Vector2 pos = mine.transform.position;
        order.Remove(id);

        var done = new HashSet<TankHealth>();
        foreach (var c in Physics2D.OverlapCircleAll(pos, blastRadius))
        {
            var hp = c.GetComponentInParent<TankHealth>();
            if (hp == null || !hp.IsAlive || !done.Add(hp)) continue;   // the owner's own tank is hurt too
            hp.ServerTakeDamage(damage, new HitInfo { attacker = OwnerClientId, source = HitSource.Mine });
        }
        DetonateRpc(id, pos);
    }

    [Rpc(SendTo.Everyone)]
    void DetonateRpc(int id, Vector2 position)
    {
        if (mines.TryGetValue(id, out var m)) { if (m != null) Destroy(m.gameObject); mines.Remove(id); }
        Sfx.Explosion();
        Fx.Ring(position, blastRadius, new Color(1f, 0.55f, 0.2f), 0.3f);
        Fx.Burst(position, 22, new Color(1f, 0.7f, 0.3f), 5f);
        CameraShake.Shake(0.1f, 0.15f);
    }

    /// Server: remove every mine (called at the start of a new round).
    public void ServerClearMines()
    {
        if (!IsServer) return;
        order.Clear();
        ClearMinesRpc();
    }

    [Rpc(SendTo.Everyone)]
    void ClearMinesRpc() => DestroyAllMines();

    void DestroyAllMines()
    {
        foreach (var m in mines.Values) if (m != null) Destroy(m.gameObject);
        mines.Clear();
    }
}

/// A single mine on the ground. Only the server's copy checks for enemies.
public class Mine : MonoBehaviour
{
    TankMines owner;
    int id;
    float armAt;
    bool isServer, exploded;
    SpriteRenderer glow;

    public static Mine Create(Vector2 position, TankMines owner, int id, float armTime, float triggerRadius, bool isServer)
    {
        var go = new GameObject("Mine");
        go.transform.position = position;

        var body = go.AddComponent<SpriteRenderer>();
        body.sprite = Fx.Circle;
        body.color = new Color(0.22f, 0.22f, 0.26f);
        body.sortingOrder = -2;
        go.transform.localScale = Vector3.one * 0.5f;

        var lightGo = new GameObject("Light");
        lightGo.transform.SetParent(go.transform, false);
        lightGo.transform.localScale = Vector3.one * 0.35f;
        var glow = lightGo.AddComponent<SpriteRenderer>();
        glow.sprite = Fx.Circle;
        glow.color = Color.red;
        glow.sortingOrder = -1;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = triggerRadius / 0.5f;   // collider radius is in local space; the mine is scaled by 0.5

        var m = go.AddComponent<Mine>();
        m.owner = owner; m.id = id; m.isServer = isServer; m.glow = glow;
        m.armAt = Time.time + armTime;
        return m;
    }

    void Update()
    {
        bool armed = Time.time >= armAt;
        float blink = Mathf.Sin(Time.time * (armed ? 10f : 3f)) > 0f ? 1f : 0.25f;
        glow.color = new Color(1f, 0.2f, 0.2f, blink);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (!isServer || exploded || Time.time < armAt) return;
        var hp = other.GetComponentInParent<TankHealth>();
        if (hp == null || !hp.IsAlive) return;   // any tank trips it, including its owner (once it's armed)
        exploded = true;
        owner.ServerDetonate(id);
    }
}
