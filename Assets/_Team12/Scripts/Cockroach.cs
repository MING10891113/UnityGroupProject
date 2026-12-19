using UnityEngine;

/// <summary>
/// A cockroach in the kitchen: scuttles around its corner in short dashes, stops, turns, and
/// runs away from the player when they come close. Decoration only (no collider).
/// After the fire starts they panic: they scatter much further across the kitchen floor, faster, and
/// no longer keep away from the player. Touching one costs the player a life (checked by GameManager).
/// Hard mode (SizeScale / SpeedScale set by GameManager): they are giant, scuttle wildly all over the
/// kitchen from the start (staying out of walls and counters), and now and then dash at the player.
/// While the café is open every roach stays inside the kitchen (the "Kichen" floor zone), in every mode.
/// With RoamAnywhere (hard mode), once the fire starts they leave the kitchen: they run along the walkable
/// map (EvacNavMesh) to random spots all over the restaurant — dining room, corridors, the counter.
/// </summary>
public class Cockroach : MonoBehaviour
{
    public float roamRadius = 0.8f;
    public float speed = 0.6f;
    public float fleeDistance = 1.5f;
    [Tooltip("起火後亂竄的範圍倍率（相對於 roamRadius）")]
    public float panicRoamScale = 4f;
    [Tooltip("起火後的速度倍率")]
    public float panicSpeedScale = 2.5f;

    [Tooltip("困難模式亂竄時，範圍再乘上這個倍率")]
    public float franticRoamScale = 3f;
    [Tooltip("困難模式：玩家在這個距離內時，有機會衝向玩家")]
    public float chargeDistance = 3.5f;

    /// <summary>Size multiplier for every roach (difficulty: 1 easy, 3 hard).</summary>
    public static float SizeScale = 1f;
    /// <summary>Speed multiplier for every roach; above 1 they also scuttle wildly from the start (hard).</summary>
    public static float SpeedScale = 1f;
    static bool Frantic => SpeedScale > 1.01f;
    /// <summary>Hard mode: roam the whole restaurant, not only the kitchen corner they start in.</summary>
    public static bool RoamAnywhere = false;
    [Tooltip("可以到處跑時，每次挑新目標有多少機率跑去別的區域")]
    [Range(0f, 1f)] public float farTripChance = 0.6f;

    readonly System.Collections.Generic.List<Vector3> route = new System.Collections.Generic.List<Vector3>();
    int routeIndex;

    public static readonly System.Collections.Generic.List<Cockroach> All = new System.Collections.Generic.List<Cockroach>();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
    bool Panicking => GameManager.Instance != null && GameManager.Instance.FireStarted;

    // The kitchen floor zone: before the fire the roaches never leave it.
    static bool kitchenLooked, haveKitchen;
    static Bounds kitchen;
    static bool InKitchen(Vector3 p)
    {
        if (!kitchenLooked)
        {
            kitchenLooked = true;
            foreach (var name in new[] { "Kichen", "Kitchen" })
            {
                var go = GameObject.Find(name);
                if (go != null && go.TryGetComponent<Renderer>(out var r)) { kitchen = r.bounds; haveKitchen = true; break; }
            }
        }
        if (!haveKitchen) return true;   // no zone in this scene: nothing to keep them in
        const float inset = 0.2f;
        return p.x > kitchen.min.x + inset && p.x < kitchen.max.x - inset && p.z > kitchen.min.z + inset && p.z < kitchen.max.z - inset;
    }
    void OnDestroy() { if (All.Count == 0) kitchenLooked = false; }   // next scene load looks again

    Vector3 home, target;
    float wait;
    Transform player;
    Vector3 baseScale;
    float appliedScale = -1f;
    float floorY, footOffset; // keep the feet on the floor when it is scaled up

    void Start()
    {
        home = transform.position;
        baseScale = transform.localScale;
        floorY = transform.position.y; footOffset = 0f;
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            float minY = float.MaxValue;
            foreach (var r in rs) minY = Mathf.Min(minY, r.bounds.min.y);
            floorY = minY;
            footOffset = transform.position.y - minY;
        }
        PickTarget();
        var gm = GameManager.Instance;
        if (gm != null) player = gm.player;
        wait = Random.value * 2f;
    }

    void PickTarget()
    {
        route.Clear();
        float radius = roamRadius * (Panicking || Frantic ? panicRoamScale : 1f) * (Frantic ? franticRoamScale : 1f);
        bool confined = !Panicking;   // café open: kitchen only
        // Hard mode: sometimes run straight at the player.
        if (Frantic && player != null)
        {
            Vector3 d = player.position - transform.position; d.y = 0f;
            Vector3 at = new Vector3(player.position.x, transform.position.y, player.position.z);
            if (d.magnitude < chargeDistance && Random.value < 0.45f && (!confined || InKitchen(at)) && Reachable(at))
            {
                target = at;
                return;
            }
        }
        // Hard mode, after the fire starts: run off to some other part of the restaurant along the walkable map.
        if (RoamAnywhere && !confined && Random.value < farTripChance && TryFarTrip()) return;
        // A spot it can actually reach in a straight line (not through a wall or a counter).
        for (int i = 0; i < 8; i++)
        {
            var r = Random.insideUnitCircle * radius;
            Vector3 t = home + new Vector3(r.x, 0f, r.y);
            if (confined && !InKitchen(t)) continue;
            if (radius <= roamRadius * 1.01f || Reachable(t)) { target = t; return; }
        }
        target = home;
    }

    bool TryFarTrip()
    {
        var nav = EvacNavMesh.Instance;
        if (nav == null || !nav.Ready) return false;
        Bounds a = nav.area;
        for (int i = 0; i < 6; i++)
        {
            var p = new Vector3(Random.Range(a.min.x, a.max.x), transform.position.y, Random.Range(a.min.z, a.max.z));
            if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) continue;
            if (Mathf.Abs(hit.position.y - floorY) > 1f) continue;                       // same floor only
            if ((hit.position - transform.position).sqrMagnitude < 9f) continue;          // somewhere else
            if (!nav.TryGetPath(transform.position, hit.position, route) || route.Count < 2) continue;
            routeIndex = 1;
            target = route[routeIndex];
            return true;
        }
        route.Clear();
        return false;
    }

    bool Reachable(Vector3 t)
    {
        Vector3 from = transform.position + Vector3.up * 0.05f, to = t + Vector3.up * 0.05f;
        foreach (var hit in Physics.RaycastAll(from, to - from, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.attachedRigidbody == null) return false; // walls, counters, furniture
        // Still on the floor there?
        return Physics.Raycast(to + Vector3.up * 0.3f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
    }

    void Update()
    {
        if (!Mathf.Approximately(appliedScale, SizeScale))
        {
            appliedScale = SizeScale;
            transform.localScale = baseScale * Mathf.Max(0.1f, SizeScale);
            var p = transform.position; p.y = floorY + footOffset * Mathf.Max(0.1f, SizeScale); transform.position = p;
        }

        float s = speed * Mathf.Max(0.1f, SpeedScale);
        if (Panicking) s *= panicSpeedScale;
        else if (Frantic) s *= 1.6f;                                     // hard: already scuttling about
        else if (player != null)
        {
            Vector3 away = transform.position - player.position; away.y = 0f;
            if (!Frantic && away.magnitude < fleeDistance)
            {
                target = home + away.normalized * roamRadius;   // run to the far side of the corner
                s *= 2.2f; wait = 0f;
            }
        }
        if (wait > 0f) { wait -= Time.deltaTime; return; }
        // Frantic: if the straight way became blocked (it moved, or ran at the player), pick again.
        if (Frantic && route.Count == 0 && Random.value < 0.02f && !Reachable(target)) PickTarget();

        Vector3 to = target - transform.position; to.y = 0f;
        if (to.magnitude < 0.03f)
        {
            if (route.Count > 0 && routeIndex < route.Count - 1) { target = route[++routeIndex]; return; } // next corner
            if (route.Count > 0) home = new Vector3(transform.position.x, home.y, transform.position.z); // arrived: new corner to scuttle around
            PickTarget();
            wait = Frantic ? Random.Range(0.05f, 0.4f) : Random.Range(0.2f, 1.5f);
            return;
        }
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), Time.deltaTime * 12f);
        transform.position += to.normalized * Mathf.Min(s * Time.deltaTime, to.magnitude);
    }
}
