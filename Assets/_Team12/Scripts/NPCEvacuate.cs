using UnityEngine;

/// <summary>
/// Customer / coworker.
///   Normal   : plays whatever Animator it has (eating, cooking...).
///   Panicking: the fire has started; it freezes in place (PanicMotion adds the shaking).
///   Evacuating: the fire alarm was pressed; it walks along the evacuation route to the exit,
///               then leaves the scene and tells GameManager.
/// No NavMesh needed: the route is a list of points (EvacRoute in the scene) that the
/// layout team can move or add to so customers don't walk through walls.
/// </summary>
public class NPCEvacuate : MonoBehaviour
{
    public enum NPCState { Normal, Panicking, Evacuating, Escaped }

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
        if (route != null && route.Length > 0)
        {
            points = new Vector3[route.Length];
            for (int i = 0; i < route.Length; i++)
                points[i] = route[i] != null ? route[i].position : transform.position;
        }
        else if (GameManager.Instance != null && GameManager.Instance.exitPoint != null)
            points = new[] { GameManager.Instance.exitPoint.position };
        else
            points = new Vector3[0];
        routeIndex = 0;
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
        if (GameManager.Instance != null) GameManager.Instance.OnPersonEscaped();
        gameObject.SetActive(false);
    }
}
