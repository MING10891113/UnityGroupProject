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

        var settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = agentRadius;
        settings.agentHeight = agentHeight;
        settings.agentClimb = agentClimb;

        data = new NavMeshData(settings.agentTypeID);
        instance = NavMesh.AddNavMeshData(data);
        op = NavMeshBuilder.UpdateNavMeshDataAsync(data, settings, sources, area);
    }

    void Update()
    {
        if (!Ready && op != null && op.isDone) { Ready = true; enabled = false; }
    }

    void OnDestroy() => instance.Remove();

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
        corners.Add(to); // finish exactly at the exit
        return corners.Count > 1;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.5f);
        Gizmos.DrawWireCube(area.center, area.size);
    }
}
