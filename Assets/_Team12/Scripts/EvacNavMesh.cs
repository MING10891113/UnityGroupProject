using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Builds a walkable map (NavMesh) of the restaurant from its colliders when the game starts,
/// in the background, so customers can find a way around walls to the exit.
/// No baking step and no extra package needed. If it isn't ready (or fails), NPCEvacuate
/// falls back to the hand-placed EvacRoute points.
/// </summary>
public class EvacNavMesh : MonoBehaviour
{
    public static EvacNavMesh Instance { get; private set; }

    [Tooltip("World-space box that contains the whole restaurant.")]
    public Bounds area = new Bounds(Vector3.zero, new Vector3(100f, 20f, 100f));
    public float agentRadius = 0.5f;
    public float agentHeight = 2f;
    public float agentClimb = 0.5f;

    [Tooltip("把沒有碰撞體的桌面、椅子等家具也當成障礙（不然客人逃生時會從桌子底下穿過去）")]
    public bool avoidColliderlessFurniture = true;

    public bool Ready { get; private set; }

    NavMeshData data;
    NavMeshDataInstance instance;
    AsyncOperation op;

    void Awake() => Instance = this;

    void Start()
    {
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(area, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                                      new List<NavMeshBuildMarkup>(), sources);
        // Ignore anything that moves (player, NPCs, carried items): only the room itself matters.
        sources.RemoveAll(s => s.component != null && s.component.GetComponentInParent<Rigidbody>() != null);

        // Furniture meshes that aren't marked Read/Write can't be read outside the editor (and
        // log an error each time). Use their bounding box instead: good enough to walk around.
        for (int i = 0; i < sources.Count; i++)
        {
            var s = sources[i];
            if (s.shape == NavMeshBuildSourceShape.Mesh && s.sourceObject is Mesh mesh && !mesh.isReadable)
            {
                var b = mesh.bounds;
                s.shape = NavMeshBuildSourceShape.Box;
                s.size = b.size;
                s.transform = s.transform * Matrix4x4.Translate(b.center);
                s.sourceObject = null;
                sources[i] = s;
            }
        }

        if (avoidColliderlessFurniture) AddFurnitureBlocks(sources);

        var settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = agentRadius;
        settings.agentHeight = agentHeight;
        settings.agentClimb = agentClimb;

        data = new NavMeshData(settings.agentTypeID);
        instance = NavMesh.AddNavMeshData(data);
        op = NavMeshBuilder.UpdateNavMeshDataAsync(data, settings, sources, area);
    }

    /// <summary>
    /// Decoration has no colliders (and the Leartes tables' collider is only the base), so the NavMesh
    /// would lead people straight through table tops and chairs. Mark the floor under every piece of
    /// low furniture without a full collider as not walkable. Tall things (door frames, shelves) and
    /// things up on the walls or ceiling are left alone, so doorways stay open.
    /// </summary>
    void AddFurnitureBlocks(List<NavMeshBuildSource> sources)
    {
        int added = 0;
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SkinnedMeshRenderer) continue;
            Bounds b = r.bounds;
            if (!area.Intersects(b)) continue;
            if (b.size.y < 0.05f || b.size.y > agentHeight * 0.9f || b.size.x > 4f || b.size.z > 4f) continue;
            if (r.GetComponentInParent<Rigidbody>() != null || r.GetComponentInParent<HideFromMiniMap>() != null) continue;
            if (r.GetComponentInParent<NPCEvacuate>() != null || r.GetComponentInParent<CatAI>() != null ||
                r.GetComponentInParent<CompanionCat>() != null || r.GetComponentInParent<Cockroach>() != null) continue;
            var own = r.GetComponent<Collider>();
            if (own != null && !own.isTrigger)
            {
                Bounds cb = own.bounds; cb.Expand(0.05f);
                if (cb.Contains(b.min) && cb.Contains(b.max)) continue; // its collider already covers it
            }
            // The floor under it.
            if (!Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.02f, b.center.z), Vector3.down, out var hit, agentHeight * 2f,
                                 ~0, QueryTriggerInteraction.Ignore)) continue;
            float floorY = hit.point.y;
            float top = b.max.y - floorY, bottom = b.min.y - floorY;
            if (top < agentHeight * 0.12f || top > agentHeight * 0.9f || bottom > agentHeight * 0.6f) continue;

            float y0 = floorY - 0.3f, y1 = b.max.y;
            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.ModifierBox,
                area = 1, // Not Walkable
                size = new Vector3(b.size.x, y1 - y0, b.size.z),
                transform = Matrix4x4.Translate(new Vector3(b.center.x, (y0 + y1) * 0.5f, b.center.z)),
            });
            added++;
        }
        Debug.Log($"[EvacNavMesh] 沒有碰撞體的家具（桌面、椅子…）{added} 件當成障礙物");
    }

    void Update()
    {
        if (!Ready && op != null && op.isDone) { Ready = true; enabled = false; }
    }

    void OnDestroy() => instance.Remove();

    // Unlike a guide line to a table, an evacuation must reach the actual door.
    // Do not project a seated NPC across a booth or append an off-mesh shortcut.
    public bool TryEvacuationPath(Vector3 from, Vector3 exit, List<Vector3> corners)
    {
        corners.Clear();
        if (!Ready || !NavMesh.SamplePosition(from, out var a, 0.45f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(exit, out var b, 0.65f, NavMesh.AllAreas)) return false;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) ||
            path.status != NavMeshPathStatus.PathComplete) return false;
        corners.AddRange(path.corners);
        return corners.Count > 0;
    }

    /// <summary>Walkable path corners from `from` to `to`, or false if there is no NavMesh path.</summary>
    public bool TryGetPath(Vector3 from, Vector3 to, List<Vector3> corners)
    {
        corners.Clear();
        if (!Ready) return false;
        float snap = Mathf.Max(2f, agentHeight);
        if (!NavMesh.SamplePosition(from, out var a, snap, NavMesh.AllAreas)) return false;
        if (!NavMesh.SamplePosition(to, out var b, snap * 1.5f, NavMesh.AllAreas)) return false;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)) return false;
        if (path.status == NavMeshPathStatus.PathInvalid) return false;
        corners.AddRange(path.corners);
        // Finish exactly at the exit, but if the path only got part of the way, don't cut through a wall.
        Vector3 last = corners.Count > 0 ? corners[corners.Count - 1] : a.position;
        Vector3 up = Vector3.up * (agentHeight * 0.5f);
        if (path.status == NavMeshPathStatus.PathComplete || Vector3.Distance(last, to) < 0.5f ||
            !Physics.Linecast(last + up, to + up, ~0, QueryTriggerInteraction.Ignore))
            corners.Add(to);
        else
            Debug.LogWarning($"[EvacNavMesh] 路線只到一半（{last}），不穿牆直接走到出口 {to}");
        return corners.Count > 1;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.5f);
        Gizmos.DrawWireCube(area.center, area.size);
    }
}
