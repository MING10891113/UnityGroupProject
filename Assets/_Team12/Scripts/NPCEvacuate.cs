using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Customer / coworker.
///   Normal   : plays whatever Animator it has (eating, cooking...).
///   Panicking: the fire has started; it freezes in place (PanicMotion adds the shaking).
///   Evacuating: the fire alarm was pressed; it walks along the evacuation route to the exit,
///               then leaves the scene and tells GameManager.
/// Path: EvacNavMesh (built automatically at start) finds a way around the walls to the exit.
/// If that isn't available, it walks the hand-placed EvacRoute points instead.
/// A customer sitting in a booth first slides out sideways along the bench to a free bit of floor
/// (checked against colliders and against table tops / chairs that have no collider), so it doesn't
/// walk straight through the table, the bench or a wall.
/// </summary>
public class NPCEvacuate : MonoBehaviour
{
    public enum NPCState { Normal, Panicking, Evacuating, Escaped }

    [Tooltip("Restaurant staff (cook, coworker) rather than a customer. Only changes how the HUD counts them.")]
    public bool isStaff;

    [Tooltip("Points to walk through, in order. The last one should be at the exit.")]
    public Transform[] route;
    public float walkSpeed = 2.2f;
    public Vector2 reactionDelay = new Vector2(0.3f, 1.5f); // seconds after the alarm before it moves

    public NPCState State { get; private set; } = NPCState.Normal;
    /// <summary>0..1 how fast it is moving right now (used by PanicMotion for the walk cycle).</summary>
    public float MoveAmount { get; private set; }

    Animator anim;
    int routeIndex;
    float leaveAt;
    bool pathPending;
    Vector3[] points = new Vector3[0];
    readonly List<Renderer> nearObstacles = new List<Renderer>();
    float bodyH = 2.2f;   // standing height (m), measured from the bones so it works while seated

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        bodyH = MeasureHeight();
    }

    public void OnFireStarted()
    {
        if (State != NPCState.Normal) return;
        State = NPCState.Panicking;
        if (anim != null) anim.speed = 0f; // freeze the eating/cooking loop
    }

    public void OnAlarm()
    {
        if (State == NPCState.Evacuating || State == NPCState.Escaped) return;
        if (State == NPCState.Normal) OnFireStarted();
        LeavingSeat = !isStaff;
        pathPending = true; // built when it starts moving (the NavMesh may still be building)
        leaveAt = Time.time + Random.Range(reactionDelay.x, reactionDelay.y);
        State = NPCState.Evacuating;
    }

    // Stop at the inside of the opening. The old ExitPoint is a gameplay trigger
    // beside the glass, not the centre of the walkable doorway.
    Vector3 destination;
    float[] remaining;
    float distanceLeft = float.MaxValue;
    public bool LeavingSeat { get; private set; }
    static readonly HashSet<NPCEvacuate> walkers = new HashSet<NPCEvacuate>();
    void OnDisable() => walkers.Remove(this);

    bool BuildPath()
    {
        var nav = EvacNavMesh.Instance;
        var exit = GameManager.Instance != null ? GameManager.Instance.exitPoint : null;
        if (nav != null && !nav.Ready) return false;
        var front = GameObject.Find("Team12_Decor/Shopfront");
        if (front != null) destination = front.transform.position + front.transform.forward * 0.94f;
        else if (exit != null) destination = exit.position;
        else if (route != null && route.Length > 0 && route[route.Length - 1]) destination = route[route.Length - 1].position;
        else return false;

        var list = new List<Vector3>();
        if (nav != null)
        {
            if (!FindStandingSpot(out Vector3 start)) return false;
            if (!nav.TryEvacuationPath(start, destination, list)) return false;
            LeavingSeat = !isStaff && (start - transform.position).sqrMagnitude > 0.25f;
        }
        else
        {
            LeavingSeat = false;
            // Legacy scenes without a navigation component have explicit waypoints.
            if (route != null)
                for (int i = 0; i + 1 < route.Length; i++) if (route[i]) list.Add(route[i].position);
            list.Add(destination);
        }
        routeIndex = 0;
        points = list.ToArray();
        remaining = new float[points.Length];
        for (int i = points.Length - 2; i >= 0; i--)
            remaining[i] = remaining[i + 1] + Vector3.Distance(points[i], points[i + 1]);
        walkers.Add(this);
        return true;
    }

    // At a merge the person closer to the end goes first. Ordering by remaining
    // path length (and id for ties) prevents two walkers waiting on each other.
    bool MustYield(Vector3 step)
    {
        foreach (var other in walkers)
        {
            if (other == this || other.distanceLeft > distanceLeft ||
                (other.distanceLeft == distanceLeft && other.GetInstanceID() > GetInstanceID())) continue;
            Vector3 d = (other.transform.position - transform.position).WithY(0f);
            if (Vector3.Dot(d, step) > 0f && (d - step).sqrMagnitude < 0.72f * 0.72f) return true;
        }
        return false;
    }

    void Update()
    {
        MoveAmount = 0f;
        if (State != NPCState.Evacuating || Time.time < leaveAt) return;
        if (pathPending)
        {
            if (!BuildPath()) { leaveAt = Time.time + 0.5f; return; }
            pathPending = false;
        }
        while (routeIndex < points.Length)
        {
            Vector3 to = (points[routeIndex] - transform.position).WithY(0f);
            float dist = to.magnitude;
            if (dist < 0.035f) { LeavingSeat = false; routeIndex++; continue; }
            distanceLeft = dist + remaining[routeIndex];
            Vector3 step = to * Mathf.Min(1f, walkSpeed * Time.deltaTime / dist);
            if (MustYield(step)) return;
            if (!LeavingSeat)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 8f);
            transform.position += step;
            MoveAmount = LeavingSeat ? 0f : 1f;
            return;
        }
        if ((transform.position - destination).WithY(0f).magnitude <= 0.72f) Escape();
        else pathPending = true;
    }

    // ---------------- getting out of the seat ----------------

    /// <summary>
    /// If the NPC is not standing on free floor (seated in a booth, or right up against the stove),
    /// the nearest spot it can step to without going through anything: sideways along the bench first,
    /// then any other direction. False only if no safe route to the aisle was found.
    /// </summary>
    bool FindStandingSpot(out Vector3 spot)
    {
        Vector3 p0 = transform.position;
        spot = p0;
        // Collider-less furniture close enough to matter (the full list is the whole restaurant).
        nearObstacles.Clear();
        var area = new Bounds(p0 + Vector3.up * (bodyH * 0.5f), new Vector3(bodyH * 4f, bodyH, bodyH * 4f));
        foreach (var rr in CatAI.ObstacleRenderers())
            if (rr != null && rr.enabled && rr.gameObject.activeInHierarchy && !(rr is SkinnedMeshRenderer) &&
                rr.bounds.Intersects(area) && !IsMover(rr.transform))
                nearObstacles.Add(rr);
        if (OnNav(p0, p0.y, out _) && BodyClear(p0)) return true;

        Vector3 r = transform.right; r.y = 0f; r = r.sqrMagnitude > 1e-4f ? r.normalized : Vector3.right;
        // The restaurant's booths are axis-aligned even when the guest faces a
        // slightly off-centre table. Slide parallel to the bench, not into its back.
        Vector3 along = Mathf.Abs(r.x) > Mathf.Abs(r.z) ? Vector3.right : Vector3.forward;
        var lateral = new[] { along, -along, r, -r };
        var others = new List<Vector3>();
        for (int i = 0; i < 16; i++) others.Add(Quaternion.Euler(0f, i * 22.5f, 0f) * r);

        if (Search(p0, lateral, out spot) || Search(p0, others.ToArray(), out spot)) return true;
        return false;
    }

    bool Search(Vector3 p0, Vector3[] dirs, out Vector3 best)
    {
        best = p0;
        float bestD = float.MaxValue;
        float step = bodyH * 0.08f, max = bodyH * 1.6f;
        foreach (var dir in dirs)
        {
            for (float d = step; d <= max && d < bestD; d += step)
            {
                if (!PathClear(p0, dir, d)) break; // a wall, a booth's side or a partition is in the way
                Vector3 p = p0 + dir * d;
                if (OnNav(p, p0.y, out Vector3 np) && BodyClear(np) && PathClear(p0, (np - p0).WithY(0f).normalized, (np - p0).WithY(0f).magnitude))
                {
                    best = new Vector3(np.x, p0.y, np.z);
                    bestD = d;
                    break;
                }
            }
        }
        return bestD < float.MaxValue;
    }

    bool OnNav(Vector3 p, float floorY, out Vector3 navPoint)
    {
        navPoint = p;
        if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, bodyH * 0.15f, UnityEngine.AI.NavMesh.AllAreas)) return false;
        if (Mathf.Abs(hit.position.y - floorY) > bodyH * 0.2f) return false;
        navPoint = hit.position;
        return true;
    }

    /// <summary>Nothing solid at knee and chest height between p0 and p0 + dir * dist.</summary>
    bool PathClear(Vector3 p0, Vector3 dir, float dist)
    {
        if (dist < 0.01f) return true;
        float rad = bodyH * 0.06f;
        foreach (float h in new[] { 0.36f, 0.62f })
        {
            foreach (var hit in Physics.SphereCastAll(p0 + Vector3.up * (bodyH * h), rad, dir, dist, ~0, QueryTriggerInteraction.Ignore))
                if (!Ignore(hit.collider) && hit.distance > 0f && !BesideSeat(hit.collider, dir)) return false;
        }
        // Table tops and chairs without colliders: don't pass through one. One that the NPC is already
        // in (knees under the table) only blocks moving further into it (towards its middle).
        float r2 = bodyH * 0.08f;
        Bounds start = new Bounds(p0 + Vector3.up * (bodyH * 0.42f), new Vector3(r2 * 2f, bodyH * 0.36f, r2 * 2f));
        Vector3 end = p0 + dir * dist;
        foreach (var rr in nearObstacles)
        {
            Bounds b = rr.bounds;
            if (b.max.y < start.min.y || b.min.y > start.max.y) continue;
            if (BesideSeat(rr, dir)) continue;
            if (b.Intersects(start))
            {
                Vector3 c = b.center;
                if ((end - c).WithY(0f).magnitude < (p0 - c).WithY(0f).magnitude - 0.01f) return false;
                continue;
            }
            for (float d = r2; d <= dist; d += r2)
            {
                start.center = p0 + dir * d + Vector3.up * (bodyH * 0.42f);
                if (b.Intersects(start)) return false;
            }
            start.center = p0 + Vector3.up * (bodyH * 0.42f);
        }
        return true;
    }

    // In a narrow booth the shoulders already overlap the edge of the table and
    // bench. They may slide along those two edges, never forward through them.
    bool BesideSeat(Component part, Vector3 dir)
    {
        if (isStaff || Mathf.Abs(Vector3.Dot(dir, transform.forward)) > 0.25f) return false;
        if (!part.name.StartsWith("SM_Booth") && !part.name.StartsWith("SM_Table")) return false;
        Bounds b = part is Collider c ? c.bounds : ((Renderer)part).bounds;
        Vector3 p = transform.position.WithY(b.center.y);
        return b.SqrDistance(p) < 0.36f * 0.36f;
    }

    /// <summary>Room for a standing person at p: no colliders and no collider-less furniture (table tops).</summary>
    bool BodyClear(Vector3 p)
    {
        float rad = bodyH * 0.11f;
        Vector3 a = p + Vector3.up * (bodyH * 0.15f + rad), b = p + Vector3.up * (bodyH * 0.95f - rad);
        foreach (var c in Physics.OverlapCapsule(a, b, rad, ~0, QueryTriggerInteraction.Ignore))
            if (!Ignore(c)) return false;
        var box = new Bounds(p + Vector3.up * (bodyH * 0.5f), new Vector3(rad * 2f, bodyH * 0.7f, rad * 2f));
        foreach (var rr in nearObstacles)
            if (rr.bounds.Intersects(box)) return false;
        return true;
    }

    bool Ignore(Collider c) => c == null || c.transform.IsChildOf(transform) || c.attachedRigidbody != null || IsMover(c.transform);

    static bool IsMover(Transform t) =>
        t.GetComponentInParent<NPCEvacuate>() != null || t.GetComponentInParent<CatAI>() != null ||
        t.GetComponentInParent<CompanionCat>() != null || t.GetComponentInParent<Cockroach>() != null;

    float MeasureHeight()
    {
        if (anim != null && anim.isHuman)
        {
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips), head = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform ul = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg), ll = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform ft = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (hips && head && ul && ll && ft)
            {
                // Bone lengths don't change when sitting: leg + hips-to-head is about 87% of the height.
                float h = (Vector3.Distance(ul.position, ll.position) + Vector3.Distance(ll.position, ft.position) +
                           Vector3.Distance(hips.position, head.position)) * 1.15f;
                if (h > 0.5f) return h;
            }
        }
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 2.2f;
        Bounds bb = rs[0].bounds;
        foreach (var rr in rs) bb.Encapsulate(rr.bounds);
        return Mathf.Max(1f, bb.size.y);
    }

    void Escape()
    {
        State = NPCState.Escaped;
        MoveAmount = 0f;
        if (GameManager.Instance != null) GameManager.Instance.OnPersonEscaped(isStaff);
        gameObject.SetActive(false);
    }
}
