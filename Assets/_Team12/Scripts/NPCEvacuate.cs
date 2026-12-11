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
    Vector3[] points;

    void Awake() => anim = GetComponentInChildren<Animator>();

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
        BuildPath();
        leaveAt = Time.time + Random.Range(reactionDelay.x, reactionDelay.y);
        State = NPCState.Evacuating;
    }

    void BuildPath()
    {
        routeIndex = 0;
        var exit = GameManager.Instance != null ? GameManager.Instance.exitPoint : null;
        Vector3? goal = exit != null ? exit.position
                      : (route != null && route.Length > 0 && route[route.Length - 1] != null ? route[route.Length - 1].position : (Vector3?)null);

        // 1) NavMesh path around the walls.
        var nav = EvacNavMesh.Instance;
        var corners = new List<Vector3>();
        if (goal.HasValue && nav != null && nav.TryGetPath(transform.position, goal.Value, corners))
        {
            points = corners.ToArray();
            return;
        }

        // 2) Hand-placed route.
        if (route != null && route.Length > 0)
        {
            var list = new List<Vector3>();
            foreach (var t in route) if (t != null) list.Add(t.position);
            points = list.ToArray();
        }
        else points = goal.HasValue ? new[] { goal.Value } : new Vector3[0];
    }

    void Update()
    {
        if (State != NPCState.Evacuating) { MoveAmount = 0f; return; }
        if (Time.time < leaveAt) { MoveAmount = 0f; return; }

        if (routeIndex >= points.Length) { Escape(); return; }

        Vector3 target = points[routeIndex];
        target.y = transform.position.y; // stay on the NPC's own floor height
        Vector3 to = target - transform.position;
        float dist = to.magnitude;
        if (dist < 0.25f) { routeIndex++; return; }

        Vector3 dir = to / dist;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
        transform.position += dir * Mathf.Min(walkSpeed * Time.deltaTime, dist);
        MoveAmount = 1f;
    }

    void Escape()
    {
        State = NPCState.Escaped;
        MoveAmount = 0f;
        if (GameManager.Instance != null) GameManager.Instance.OnPersonEscaped(isStaff);
        gameObject.SetActive(false);
    }
}
