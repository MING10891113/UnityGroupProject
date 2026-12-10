using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A lost cat (the scene has two).
///   Idle    : during the shift it pads around near where it was placed.
///   Hidden  : when the fire starts it runs off to a hide spot no other cat has taken
///             (teleports, so no NavMesh is needed). Look at it + E to pick it up.
///   Carried : in the player's arms (hidden from view). Q puts it down again.
///   Rescued : delivered to the exit; it sits there.
/// Uses the Realistic Cat Demo animator states (Idle / Walk / Sitting_Idle) when present.
/// </summary>
public class CatAI : MonoBehaviour, IInteractable
{
    public enum CatState { Idle, Hidden, Carried, Rescued }

    [Tooltip("Floor-level points. Each cat takes a different one when the fire starts.")]
    public Transform[] hideSpots;

    [Header("Wander during the shift")]
    public float wanderRadius = 1.5f;
    public float walkSpeed = 0.35f;
    public Vector2 pauseRange = new Vector2(2f, 5f);

    [Header("Optional meow hint")]
    public AudioSource meowSource;
    public float minMeowInterval = 5f;
    public float maxMeowInterval = 10f;

    public CatState State { get; private set; } = CatState.Idle;

    static readonly HashSet<Transform> takenSpots = new HashSet<Transform>();

    Animator anim;
    Vector3 home;
    Vector3 wanderTarget;
    float pauseUntil;
    bool walking;
    float feetOffset; // distance from the pivot down to the cat's feet

    static readonly int IdleHash = Animator.StringToHash("Idle");
    static readonly int WalkHash = Animator.StringToHash("Walk");
    static readonly int SitHash = Animator.StringToHash("Sitting_Idle");

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        home = transform.position;
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            feetOffset = transform.position.y - b.min.y;
        }
    }

    void OnDestroy() => takenSpots.Clear();

    void Start()
    {
        pauseUntil = Time.time + Random.Range(pauseRange.x, pauseRange.y);
        PlayAnim(IdleHash);
    }

    void Update()
    {
        if (State != CatState.Idle || wanderRadius <= 0f) return;

        if (!walking)
        {
            if (Time.time < pauseUntil) return;
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            wanderTarget = new Vector3(home.x + r.x, transform.position.y, home.z + r.y);
            if (!HasGroundAt(wanderTarget))
            {
                // e.g. the cat is on a table: don't walk off the edge, try again later
                pauseUntil = Time.time + 1f;
                return;
            }
            walking = true;
            PlayAnim(WalkHash);
        }

        Vector3 to = wanderTarget - transform.position; to.y = 0f;
        bool blocked = Physics.Raycast(transform.position + Vector3.up * 0.15f, to.normalized, 0.4f,
                                       ~0, QueryTriggerInteraction.Ignore);
        if (to.magnitude < 0.05f || blocked)
        {
            walking = false;
            pauseUntil = Time.time + Random.Range(pauseRange.x, pauseRange.y);
            PlayAnim(Random.value < 0.4f ? SitHash : IdleHash);
            return;
        }
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 4f);
        transform.position += to.normalized * Mathf.Min(walkSpeed * Time.deltaTime, to.magnitude);
    }

    /// <summary>Is there a surface at the cat's current feet height under `pivotPos`?</summary>
    bool HasGroundAt(Vector3 pivotPos)
    {
        float feetY = transform.position.y - feetOffset;
        Vector3 origin = new Vector3(pivotPos.x, feetY + 0.3f, pivotPos.z);
        return Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.6f, ~0, QueryTriggerInteraction.Ignore)
               && Mathf.Abs(hit.point.y - feetY) < 0.25f;
    }

    public void OnFireStarted()
    {
        if (State != CatState.Idle) return;
        State = CatState.Hidden;
        walking = false;

        var spot = PickFreeSpot();
        if (spot != null)
        {
            takenSpots.Add(spot);
            transform.SetPositionAndRotation(spot.position + Vector3.up * feetOffset, spot.rotation);
        }
        PlayAnim(IdleHash);

        if (meowSource != null)
            Invoke(nameof(Meow), Random.Range(minMeowInterval, maxMeowInterval));
    }

    Transform PickFreeSpot()
    {
        if (hideSpots == null || hideSpots.Length == 0) return null;
        var free = new List<Transform>();
        foreach (var s in hideSpots)
            if (s != null && !takenSpots.Contains(s)) free.Add(s);
        if (free.Count == 0) // more cats than spots: share
            foreach (var s in hideSpots) if (s != null) free.Add(s);
        return free.Count > 0 ? free[Random.Range(0, free.Count)] : null;
    }

    void Meow()
    {
        if (State != CatState.Hidden) return;
        meowSource.Play();
        Invoke(nameof(Meow), Random.Range(minMeowInterval, maxMeowInterval));
    }

    public string InteractionPrompt => "按 E 抱起貓咪";

    public bool CanInteract(InteractionController interactor) =>
        State == CatState.Hidden && interactor.CarriedCat == null;

    public void Interact(InteractionController interactor)
    {
        if (!CanInteract(interactor)) return;
        State = CatState.Carried;
        CancelInvoke();
        interactor.BeginCarry(this);
        gameObject.SetActive(false); // "in the player's arms"
    }

    /// <summary>Q while carrying: the cat is set down and can be picked up again.</summary>
    public void PutDown(Vector3 floorPoint)
    {
        State = CatState.Hidden;
        transform.position = floorPoint + Vector3.up * feetOffset;
        gameObject.SetActive(true);
        PlayAnim(IdleHash);
        if (meowSource != null) Invoke(nameof(Meow), Random.Range(minMeowInterval, maxMeowInterval));
    }

    /// <summary>Delivered to the exit.</summary>
    public void Rescue(Vector3 floorPoint)
    {
        State = CatState.Rescued;
        CancelInvoke();
        transform.position = floorPoint + Vector3.up * feetOffset;
        gameObject.SetActive(true);
        PlayAnim(SitHash);
    }

    void PlayAnim(int stateHash)
    {
        if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return;
        if (anim.HasState(0, stateHash)) anim.CrossFade(stateHash, 0.2f, 0);
    }
}
