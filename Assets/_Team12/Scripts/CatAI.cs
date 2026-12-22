using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A lost cat (the scene has two).
///   Idle    : during the shift it pads around near where it was placed.
///   Hidden  : when the fire starts it runs off to a hide spot no other cat has taken
///             (teleports, so no NavMesh is needed). Scared, it yowls every few seconds (3D sound,
///             so you can find it by ear) and now and then dashes about near its hiding place.
///             Look at it + E to pick it up.
///   Carried : held in the player's arms, in front of the camera. Q puts it down again.
///   Rescued : delivered to the exit; it pads around there and sits down now and then.
/// Every place the cat is put (hide spot, put down, rescued) is checked against both colliders
/// and visible meshes, so it doesn't end up inside a table top or a door frame.
/// Uses the Realistic Cat Demo animator states (Idle / Walk / Run / Sitting_Idle) when present.
/// The rescue cats (cat_5) are a still model, so at start each one gets a copy of the briefing-room
/// DisplayCat (bones + Animator) as its body, sized and placed like the original, with the original's
/// fur texture; the original mesh is hidden. Its own colliders and scripts are kept.
/// </summary>
public class CatAI : MonoBehaviour, IInteractable
{
    public enum CatState { Idle, Hidden, Carried, Rescued }

    [Tooltip("Floor-level points. Each cat takes a different one when the fire starts.")]
    public Transform[] hideSpots;

    [Tooltip("換成準備室有骨架的貓當身體（會走路、跑、坐）；cat_5 本身是不會動的模型")]
    public bool useAnimatedBody = true;

    [Header("Wander during the shift")]
    public float wanderRadius = 1.5f;
    public float walkSpeed = 0.35f;
    public Vector2 pauseRange = new Vector2(2f, 5f);

    [Header("Scared after the fire starts")]
    [Tooltip("How far (in cat body lengths) it may dash about around its hiding place.")]
    public float panicRadius = 2.5f;
    [Tooltip("Dash speed in body lengths per second.")]
    public float runSpeed = 2.2f;
    public Vector2 cowerRange = new Vector2(2f, 5f);
    [Tooltip("簡單模式：躲好後待著不動（不會在附近亂跑）")]
    public bool stayStill;
    [Tooltip("困難模式：玩家靠太近或火燒過來時，跑到別的藏身處")]
    public bool relocate;
    [Tooltip("玩家多近（公尺）會把貓嚇跑")]
    public float relocateDistance = 3f;
    [Tooltip("被玩家嚇跑最多幾次（之後就不跑了，不然永遠抓不到）")]
    public int maxPlayerScares = 2;
    [Tooltip("跑走一次後，多久內不會再跑")]
    public float relocateCooldown = 12f;

    [Header("Voice (sounds are made in code; drop your own clips in to replace them)")]
    public AudioSource meowSource;
    [Tooltip("Scared yowls while hiding after the fire starts. Empty = generated (harsh, raspy stress call).")]
    public AudioClip[] panicClips;
    [Tooltip("Whiny, sulky mews while being carried. Empty = generated (long, clean, slowly falling mew).")]
    public AudioClip[] whineClips;
    public float minMeowInterval = 2f;
    public float maxMeowInterval = 4f;
    [Range(0f, 1f)] public float meowVolume = 1f;

    [Header("Carried: looks at you / looks away / struggles")]
    [Tooltip("Seconds between struggles (min, max).")]
    public Vector2 struggleGap = new Vector2(4f, 8f);
    [Tooltip("How long one struggle lasts (min, max).")]
    public Vector2 struggleLength = new Vector2(3.5f, 5f);
    [Tooltip("How hard the cat pushes the balance off centre (per second).")]
    public float strugglePush = 1.1f;
    [Tooltip("How hard the mouse buttons push it back (per second).")]
    public float balanceControl = 2.4f;

    [Header("Carried")]
    [Tooltip("Where the cat is held in front of the camera, in body lengths (forward, down).")]
    public Vector2 carryOffset = new Vector2(0.8f, 0.35f);
    [Tooltip("How far the cat leans back (nose up) in your arms, degrees.")]
    public float carryTilt = 55f;
    public Color armColor = new Color(0.93f, 0.76f, 0.63f);
    public Color sleeveColor = new Color(0.2f, 0.25f, 0.32f);
    [Tooltip("穿著防火裝時袖子的顏色")]
    public Color suitSleeveColor = new Color(0.78f, 0.74f, 0.62f);
    Material clothMat;

    public CatState State { get; private set; } = CatState.Idle;

    static readonly HashSet<Transform> takenSpots = new HashSet<Transform>();
    static List<Renderer> obstacleRenderers;
    static AudioClip[] genPanic, genWhine;

    /// <summary>While carried: the cat is struggling and the player must keep it balanced.</summary>
    public bool IsStruggling { get; private set; }
    /// <summary>-1 (falls off left) .. 0 (balanced) .. +1 (falls off right).</summary>
    public float Balance { get; private set; }
    /// <summary>0..1: how much of the current struggle is left.</summary>
    public float StruggleLeft01 => IsStruggling ? Mathf.Clamp01((struggleEnd - Time.time) / Mathf.Max(0.1f, struggleDur)) : 0f;

    enum CarryMood { Look, Away, Struggle }
    CarryMood mood;
    float moodUntil, struggleEnd, struggleDur, nextStruggle, pushDir, pushUntil, nextWhine, awayYaw;

    Animator anim;
    Vector3 home;
    Vector3 wanderTarget;
    float pauseUntil;
    bool walking;
    float feetOffset;      // distance from the pivot down to the cat's feet
    float bodyLen = 0.5f;  // nose to tail (m)
    float bodyH = 0.35f;   // height (m)
    Vector3 localCenter;   // body centre in the cat's own frame
    Collider[] cols;
    Renderer[] rends;
    InteractionController carrier;
    Collider carrierCol;
    PlayerCrouch carrierCrouch;
    float cradle;            // 0 = held upright, 1 = cradled lying across the arms (crouching)
    readonly System.Collections.Generic.Queue<Vector3> leavePath = new System.Collections.Generic.Queue<Vector3>();   // run out through the open door
    Vector3 panicCenter;
    float nextMeow;
    Transform mySpot;
    bool relocating;
    float relocateEnd, nextRelocate;
    int playerScares;
    bool scaredByPlayer;

    static readonly int IdleHash = Animator.StringToHash("Idle");
    static readonly int WalkHash = Animator.StringToHash("Walk");
    static readonly int RunHash = Animator.StringToHash("Run");
    static readonly int SitHash = Animator.StringToHash("Sitting_Idle");

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        home = transform.position;
        cols = GetComponentsInChildren<Collider>();
        rends = GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            feetOffset = transform.position.y - b.min.y;
            bodyLen = Mathf.Max(0.1f, Mathf.Max(b.size.x, b.size.z));
            bodyH = Mathf.Max(0.1f, b.size.y);
            localCenter = Quaternion.Inverse(transform.rotation) * (b.center - transform.position);
        }
        if (meowSource == null)
        {
            meowSource = gameObject.AddComponent<AudioSource>();
            meowSource.playOnAwake = false;
            meowSource.spatialBlend = 1f;
            meowSource.rolloffMode = AudioRolloffMode.Logarithmic;
            meowSource.minDistance = 3f;
            meowSource.maxDistance = 40f;
            meowSource.dopplerLevel = 0f;
        }
        if (genPanic == null)
        {
            genPanic = new AudioClip[3];
            genWhine = new AudioClip[3];
            for (int i = 0; i < 3; i++)
            {
                genPanic[i] = MakePanicYowl("CatPanicYowl" + i, 41 + i);
                genWhine[i] = MakeWhine("CatWhine" + i, 61 + i);
            }
        }
    }

    void OnDestroy()
    {
        if (arms != null) Destroy(arms);
        takenSpots.Clear();
        obstacleRenderers = null;
    }

    void Start()
    {
        if (useAnimatedBody && (anim == null || anim.runtimeAnimatorController == null)) GiveAnimatedBody();
        pauseUntil = Time.time + Random.Range(pauseRange.x, pauseRange.y);
        PlayAnim(IdleHash);
    }

    void Update()
    {
        if (State == CatState.Idle) UpdateWander();
        else if (State == CatState.Hidden) UpdatePanic();
        else if (State == CatState.Carried) UpdateCarried();
        else if (State == CatState.Rescued) { if (leavePath.Count > 0) UpdateLeave(); else UpdateWander(); }
    }

    void LateUpdate()
    {
        if (State != CatState.Carried || carrier == null) { if (arms != null && arms.activeSelf) arms.SetActive(false); return; }
        Transform eye = carrier.eye != null ? carrier.eye.transform : carrier.transform;
        float near = carrier.eye != null ? carrier.eye.nearClipPlane : 0.1f;
        // Held up in front of you, facing you, leaning back with its belly on your arms.
        // Looking away = turned to one side; struggling = squirming and leaning with the balance.
        float yaw = 180f, roll = 0f, pitch = -carryTilt;
        float t = Time.time;
        if (mood == CarryMood.Away) yaw += awayYaw;
        if (IsStruggling)
        {
            yaw += Mathf.Sin(t * 6.3f) * 18f;
            pitch += Mathf.Sin(t * 9.1f) * 10f;
            roll = Mathf.Sin(t * 8f) * 12f - Balance * 35f;
        }
        Quaternion rot = eye.rotation * Quaternion.Euler(pitch, yaw, roll);
        float fwd = Mathf.Max(bodyLen * carryOffset.x, near + bodyLen * 0.45f);
        Vector3 center = eye.position + eye.forward * fwd - eye.up * (bodyLen * carryOffset.y)
                         + eye.right * (Balance * bodyLen * 0.35f);

        // Crouching: the cat is cradled lying across the arms (nose to one side) instead of held upright,
        // so it can be carried low without going into the floor or covering the middle of the view.
        if (carrierCol == null) carrierCol = carrier.GetComponent<Collider>();
        if (carrierCrouch == null) carrierCrouch = carrier.GetComponent<PlayerCrouch>();
        bool crouching = carrierCrouch != null && carrierCrouch.IsCrouching;
        cradle = Mathf.MoveTowards(cradle, crouching ? 1f : 0f, Time.deltaTime / 0.3f);
        if (cradle > 0f)
        {
            Vector3 flatRight = Vector3.ProjectOnPlane(eye.right, Vector3.up).normalized;
            Quaternion lying = Quaternion.LookRotation(flatRight, Vector3.up)
                               * Quaternion.Euler(pitch * 0.15f + carryTilt * 0.15f, yaw - 180f, roll);
            Vector3 low = eye.position + eye.forward * fwd - eye.up * (bodyLen * carryOffset.y * 0.7f)
                          + eye.right * (Balance * bodyLen * 0.35f);
            if (carrierCol != null) low.y = Mathf.Max(low.y, carrierCol.bounds.min.y + bodyH * 0.6f);
            float c = Mathf.SmoothStep(0f, 1f, cradle);
            rot = Quaternion.Slerp(rot, lying, c);
            center = Vector3.Lerp(center, low, c);
        }
        // Never hold the cat down through the floor.
        if (carrierCol != null) center.y = Mathf.Max(center.y, carrierCol.bounds.min.y + bodyH * 0.6f);
        transform.SetPositionAndRotation(center - rot * localCenter, rot);
        PlaceArms(eye, center, near);
    }

    // Two simple forearms coming up from the bottom of the view and holding the cat under its chest.
    GameObject arms;
    Transform[] armParts;

    void PlaceArms(Transform eye, Vector3 catCenter, float near)
    {
        // The player's HeldItemArms draws proper hands for the cat too; these simple forearms are the fallback.
        if (carrier != null && carrier.GetComponent<HeldItemArms>() != null)
        {
            if (arms != null && arms.activeSelf) arms.SetActive(false);
            return;
        }
        if (arms == null) BuildArms();
        if (!arms.activeSelf) arms.SetActive(true);
        if (clothMat != null) clothMat.color = PlayerBackpack.SuitOn ? suitSleeveColor : sleeveColor;
        float L = bodyLen;
        for (int side = 0; side < 2; side++)
        {
            float sx = side == 0 ? -1f : 1f;
            Vector3 elbow = eye.position + eye.forward * Mathf.Max(near + 0.05f, L * 0.35f) - eye.up * (L * 0.75f) + eye.right * (sx * L * 0.42f);
            Vector3 hand = catCenter - eye.up * (L * 0.12f) + eye.right * (sx * L * 0.2f) - eye.forward * (L * 0.12f);
            Vector3 wrist = Vector3.Lerp(elbow, hand, 0.55f);
            Segment(armParts[side * 3 + 0], elbow, wrist, L * 0.085f);   // sleeve
            Segment(armParts[side * 3 + 1], wrist, hand, L * 0.065f);    // forearm
            armParts[side * 3 + 2].position = hand + (hand - wrist).normalized * (L * 0.04f);   // hand
            armParts[side * 3 + 2].rotation = Quaternion.LookRotation(hand - wrist, eye.up);
            armParts[side * 3 + 2].localScale = new Vector3(L * 0.16f, L * 0.07f, L * 0.2f);
        }
    }

    static void Segment(Transform t, Vector3 a, Vector3 b, float radius)
    {
        Vector3 d = b - a;
        t.position = (a + b) * 0.5f;
        t.rotation = Quaternion.FromToRotation(Vector3.up, d);
        t.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f);
    }

    void BuildArms()
    {
        arms = new GameObject(name + "_CarryArms");
        var shader = Shader.Find("Standard");
        var skin = new Material(shader) { color = armColor };
        var cloth = clothMat = new Material(shader) { color = sleeveColor };
        armParts = new Transform[6];
        for (int i = 0; i < 6; i++)
        {
            var part = GameObject.CreatePrimitive(i % 3 == 2 ? PrimitiveType.Sphere : PrimitiveType.Capsule);
            Destroy(part.GetComponent<Collider>());
            part.name = i % 3 == 0 ? "Sleeve" : i % 3 == 1 ? "Forearm" : "Hand";
            part.transform.SetParent(arms.transform, false);
            var r = part.GetComponent<Renderer>();
            r.sharedMaterial = i % 3 == 0 ? cloth : skin;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            armParts[i] = part.transform;
        }
    }

    // ---------------- shift: calm wandering ----------------

    void UpdateWander()
    {
        if (wanderRadius <= 0f) return;
        if (!walking)
        {
            if (Time.time < pauseUntil) return;
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            wanderTarget = new Vector3(home.x + r.x, transform.position.y, home.z + r.y);
            if (!HasGroundAt(wanderTarget) || !IsClear(SnapToGround(wanderTarget - Vector3.up * feetOffset)))
            {
                // e.g. the cat is on a table: don't walk off the edge, try again later
                pauseUntil = Time.time + 1f;
                return;
            }
            walking = true;
            PlayAnim(WalkHash);
        }
        if (StepTowards(wanderTarget, walkSpeed))
        {
            walking = false;
            pauseUntil = Time.time + Random.Range(pauseRange.x, pauseRange.y);
            PlayAnim(Random.value < 0.4f ? SitHash : IdleHash);
        }
    }

    /// <summary>Moves towards target; true when it got there or something is in the way.</summary>
    bool StepTowards(Vector3 target, float speed)
    {
        Vector3 to = target - transform.position; to.y = 0f;
        bool blocked = to.sqrMagnitude > 0.0001f &&
                       Physics.Raycast(transform.position + Vector3.up * Mathf.Min(0.15f, bodyH * 0.4f), to.normalized,
                                       bodyLen * 0.6f, ~0, QueryTriggerInteraction.Ignore);
        if (to.magnitude < 0.05f || blocked) return true;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 6f);
        transform.position += to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
        return false;
    }

    /// <summary>Is there a surface at the cat's current feet height under `pivotPos`?</summary>
    bool HasGroundAt(Vector3 pivotPos)
    {
        float feetY = transform.position.y - feetOffset;
        Vector3 origin = new Vector3(pivotPos.x, feetY + 0.3f, pivotPos.z);
        return Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.6f, ~0, QueryTriggerInteraction.Ignore)
               && Mathf.Abs(hit.point.y - feetY) < 0.25f;
    }

    // ---------------- fire: hide, yowl, dash about ----------------

    public void OnFireStarted()
    {
        if (State != CatState.Idle) return;
        State = CatState.Hidden;
        walking = false;

        MoveToSpot(FixedSpot() ?? PickFreeSpot());
        nextRelocate = Time.time + 6f; // give the player a moment before it can run off
        StartPanic();
    }

    void MoveToSpot(Transform spot)
    {
        if (spot == null) return;
        if (mySpot != null) takenSpots.Remove(mySpot);
        mySpot = spot;
        takenSpots.Add(spot);
        Vector3 feet = FindClearSpot(spot.position, bodyLen * 3f);
        transform.SetPositionAndRotation(feet + Vector3.up * feetOffset, spot.rotation);
    }

    /// <summary>
    /// Hard mode: the player came too close (or a fire is getting near). Dash away for a moment,
    /// then turn up at another hiding place.
    /// </summary>
    bool CheckRelocate()
    {
        if (!relocate || Time.time < nextRelocate) return false;
        Vector3 feet = transform.position - Vector3.up * feetOffset;
        var gm = GameManager.Instance;
        Transform player = gm != null ? gm.player : null;

        Vector3 away = Vector3.zero;
        bool fire = NearFire(feet, 1.6f);
        bool scared = false;
        if (!fire && player != null && playerScares < maxPlayerScares)
        {
            Vector3 d = feet - player.position; d.y = 0f;
            if (d.magnitude < relocateDistance) { scared = true; away = d.normalized; }
        }
        if (!fire && !scared) return false;
        if (fire) away = Random.insideUnitSphere.WithY(0f).normalized;

        relocating = true;
        scaredByPlayer = scared;
        relocateEnd = Time.time + 1.1f;
        Vector3 target = feet + away * (bodyLen * 3f);
        wanderTarget = (IsClear(target) ? target : feet) + Vector3.up * feetOffset;
        walking = false;
        PlayAnim(RunHash, WalkHash);
        Meow(PanicSet(), 1f);
        return true;
    }

    void UpdateRelocate()
    {
        StepTowards(wanderTarget, bodyLen * runSpeed * 1.5f);
        if (Time.time < relocateEnd) return;
        relocating = false;
        var next = PickFreeSpot(mySpot);
        if (next != null) MoveToSpot(next);
        if (scaredByPlayer)
        {
            playerScares++;
            if (GameManager.Instance != null) GameManager.Instance.ShowNotice(Loc.T("貓咪被你嚇跑了！跟著叫聲再找找", "You scared the cat away! Follow the meows again"), 3f);
        }
        nextRelocate = Time.time + relocateCooldown;
        StartPanic();
    }

    void StartPanic()
    {
        panicCenter = transform.position - Vector3.up * feetOffset;
        walking = false;
        pauseUntil = Time.time + Random.Range(cowerRange.x, cowerRange.y);
        nextMeow = Time.time + Random.Range(0.5f, 2f);
        PlayAnim(IdleHash);
    }

    void UpdatePanic()
    {
        var gm = GameManager.Instance;
        bool fire = gm == null || gm.FireStarted;
        if (!fire) return;

        if (relocating) { UpdateRelocate(); return; }
        if (CheckRelocate()) return;

        if (Time.time >= nextMeow)
        {
            Meow(PanicSet(), walking ? 1f : 0.85f);
            nextMeow = Time.time + Random.Range(minMeowInterval, maxMeowInterval);
        }
        if (stayStill) return; // easy mode: stays put in its hiding place

        if (!walking)
        {
            if (Time.time < pauseUntil) return;
            // Dash to another clear bit of floor near the hiding place.
            Vector2 r = Random.insideUnitCircle * (bodyLen * panicRadius);
            Vector3 feetTarget = panicCenter + new Vector3(r.x, 0f, r.y);
            if (!IsClear(feetTarget) || NearFire(feetTarget))
            {
                pauseUntil = Time.time + 0.5f;
                return;
            }
            wanderTarget = feetTarget + Vector3.up * feetOffset;
            walking = true;
            PlayAnim(RunHash, WalkHash);
            if (Random.value < 0.6f) { Meow(PanicSet(), 1f); nextMeow = Time.time + Random.Range(minMeowInterval, maxMeowInterval); }
        }
        if (StepTowards(wanderTarget, bodyLen * runSpeed))
        {
            walking = false;
            pauseUntil = Time.time + Random.Range(cowerRange.x, cowerRange.y);
            PlayAnim(Random.value < 0.3f ? SitHash : IdleHash);
        }
    }

    bool NearFire(Vector3 p, float radiusScale = 1f)
    {
        foreach (var n in FindObjectsByType<FireNode>(FindObjectsSortMode.None))
        {
            if (n.CurrentState != FireNode.State.Burning) continue;
            Vector3 d = n.transform.position - p; d.y = 0f;
            if (d.magnitude < n.DangerRadius * radiusScale) return true;
        }
        return false;
    }

    /// <summary>The mode's fixed hiding place (easy: the toilets, for a demo that goes the same way every time).</summary>
    Transform FixedSpot()
    {
        var gm = GameManager.Instance;
        string want = gm != null ? gm.Settings.catSpot : null;
        if (string.IsNullOrEmpty(want) || hideSpots == null) return null;
        foreach (var s in hideSpots)
            if (s != null && s.name == want && !takenSpots.Contains(s)) return s;
        return null;
    }

    Transform PickFreeSpot(Transform except = null)
    {
        if (hideSpots == null || hideSpots.Length == 0) return null;
        var free = new List<Transform>();
        foreach (var s in hideSpots)
            if (s != null && s != except && !takenSpots.Contains(s) && !NearFire(s.position, 1.3f)) free.Add(s);
        if (free.Count == 0) // more cats than spots: share
            foreach (var s in hideSpots) if (s != null && s != except) free.Add(s);
        return free.Count > 0 ? free[Random.Range(0, free.Count)] : null;
    }

    AudioClip[] PanicSet() => panicClips != null && panicClips.Length > 0 ? panicClips : genPanic;
    AudioClip[] WhineSet() => whineClips != null && whineClips.Length > 0 ? whineClips : genWhine;

    void Meow(AudioClip[] set, float vol)
    {
        if (meowSource == null || set == null || set.Length == 0) return;
        var clip = set[Random.Range(0, set.Length)];
        if (clip == null) return;
        meowSource.pitch = Random.Range(0.94f, 1.08f);
        meowSource.PlayOneShot(clip, vol * meowVolume);
    }

    // ---------------- carried: look at you, look away, struggle ----------------

    void BeginCarryMoods()
    {
        mood = CarryMood.Look;
        moodUntil = Time.time + Random.Range(1.5f, 2.5f);
        nextStruggle = Time.time + Random.Range(2.5f, 4f);
        nextWhine = Time.time + Random.Range(0.8f, 2f);
        IsStruggling = false;
        Balance = 0f;
    }

    void UpdateCarried()
    {
        if (carrier == null) return;
        float t = Time.time;

        if (IsStruggling)
        {
            // The cat shoves one way, then the other; leaning further makes it easier to tip.
            if (t >= pushUntil)
            {
                // Half the time it keeps leaning the way it already leans, otherwise a random way.
                pushDir = Random.value < 0.5f && Balance != 0f ? Mathf.Sign(Balance) : (Random.value < 0.5f ? -1f : 1f);
                pushUntil = t + Random.Range(0.5f, 1.2f);
            }
            float input = (Input.GetMouseButton(1) ? 1f : 0f) - (Input.GetMouseButton(0) ? 1f : 0f);
            float v = pushDir * strugglePush * Random.Range(0.7f, 1.3f) + Balance * 0.9f + input * balanceControl;
            Balance += v * Time.deltaTime;
            if (Mathf.Abs(Balance) >= 1f) { Escape(); return; }
            if (t >= struggleEnd)
            {
                IsStruggling = false;
                mood = CarryMood.Look;
                moodUntil = t + Random.Range(1.5f, 3f);
                nextStruggle = t + Random.Range(struggleGap.x, struggleGap.y);
                PlayAnim(IdleHash);
                Meow(WhineSet(), 0.55f);
                nextWhine = t + Random.Range(2.5f, 5f);
            }
            return;
        }

        Balance = Mathf.MoveTowards(Balance, 0f, Time.deltaTime * 1.5f);
        if (t >= nextStruggle)
        {
            IsStruggling = true;
            mood = CarryMood.Struggle;
            struggleDur = Random.Range(struggleLength.x, struggleLength.y);
            struggleEnd = t + struggleDur;
            pushUntil = 0f;
            PlayAnim(RunHash, WalkHash);   // legs flailing
            Meow(PanicSet(), 0.6f);
            return;
        }
        if (t >= moodUntil)
        {
            // Alternate between looking up at you and looking away.
            if (mood == CarryMood.Look) { mood = CarryMood.Away; awayYaw = (Random.value < 0.5f ? -1f : 1f) * Random.Range(45f, 75f); }
            else mood = CarryMood.Look;
            moodUntil = t + (mood == CarryMood.Look ? Random.Range(1.5f, 3f) : Random.Range(1f, 2.5f));
        }
        if (t >= nextWhine)
        {
            Meow(WhineSet(), 0.55f);   // it's right in front of you: not too loud
            nextWhine = t + Random.Range(3f, 6f);
        }
    }

    /// <summary>The balance tipped over: the cat wriggles free, lands nearby and runs off again.</summary>
    void Escape()
    {
        var who = carrier;
        IsStruggling = false;
        Balance = 0f;
        carrier = null;
        if (who != null) who.ReleaseCarriedCat();
        SetHeld(false);
        State = CatState.Hidden;
        Transform eye = who != null && who.eye != null ? who.eye.transform : transform;
        Vector3 fwd = eye.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        Vector3 start = (who != null ? who.transform.position : transform.position) + fwd.normalized * bodyLen * 1.5f;
        // The player's pivot is not at their feet: start from the floor the player stands on,
        // otherwise the cat lands at waist height and floats in the air.
        var playerBody = GameManager.Instance != null && GameManager.Instance.player != null ? GameManager.Instance.player : (who != null ? who.transform : null);
        if (playerBody != null) start.y = FeetOf(playerBody);
        Vector3 feet = FindClearSpot(start, bodyLen * 4f);
        transform.SetPositionAndRotation(feet + Vector3.up * feetOffset, Quaternion.LookRotation(fwd));
        StartPanic();
        pauseUntil = Time.time;   // dash off straight away
        Meow(PanicSet(), 1f);
        nextMeow = Time.time + Random.Range(minMeowInterval, maxMeowInterval);
        if (GameManager.Instance != null) GameManager.Instance.ShowNotice(Loc.T("貓咪掙脫了！再把牠抱起來", "The cat got away! Pick it up again"), 3f);
    }

    // ---------------- player interaction ----------------

    public string InteractionPrompt => Loc.T("按 E 抱起貓咪", "Press E to pick up the cat");

    /// <summary>Has the player picked this cat up at least once (used for the "cats not found yet" counter)?</summary>
    public bool Found { get; private set; }

    public bool CanInteract(InteractionController interactor) =>
        State == CatState.Hidden && interactor.CarriedCat == null;

    public void Interact(InteractionController interactor)
    {
        if (!CanInteract(interactor)) return;
        State = CatState.Carried;
        Found = true;
        relocating = false;
        walking = false;
        interactor.BeginCarry(this);
        carrier = interactor;
        SetHeld(true);
        PlayAnim(IdleHash);
        BeginCarryMoods();
    }

    /// <summary>Colliders off and no shadow while in the player's arms (it's right in front of the camera).</summary>
    void SetHeld(bool held)
    {
        foreach (var c in cols) if (c != null) c.enabled = !held;
        foreach (var r in rends)
            if (r != null) r.shadowCastingMode = held ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
    }

    /// <summary>Q while carrying: the cat is set down and can be picked up again.</summary>
    public void PutDown(Vector3 floorPoint)
    {
        carrier = null;
        IsStruggling = false; Balance = 0f;
        SetHeld(false);
        State = CatState.Hidden;
        Vector3 feet = FindClearSpot(floorPoint, bodyLen * 3f);
        transform.SetPositionAndRotation(feet + Vector3.up * feetOffset, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        gameObject.SetActive(true);
        StartPanic();
    }

    /// <summary>Delivered to the exit.</summary>
    public void Rescue(Vector3 floorPoint)
    {
        carrier = null;
        IsStruggling = false; Balance = 0f;
        SetHeld(false);
        State = CatState.Rescued;
        walking = false;
        Vector3 feet = FindClearSpot(floorPoint, bodyLen * 5f);
        transform.SetPositionAndRotation(feet + Vector3.up * feetOffset, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        gameObject.SetActive(true);
        // Safe now: it sits for a bit, then pads around near the exit.
        home = transform.position;
        wanderRadius = Mathf.Max(wanderRadius, bodyLen * 3f);
        pauseUntil = Time.time + Random.Range(1.5f, 3f);
        PlayAnim(SitHash);
    }

    /// <summary>
    /// The front door is open: a rescued cat runs along these points (in front of the doorway, through the
    /// open middle of the door, then outside) and is gone once outside.
    /// </summary>
    public void RunOut(params Vector3[] path)
    {
        if (State != CatState.Rescued || path == null || path.Length == 0) return;
        leavePath.Clear();
        foreach (var p in path) leavePath.Enqueue(new Vector3(p.x, transform.position.y, p.z));
        walking = false;
        PlayAnim(RunHash, WalkHash);
    }

    void UpdateLeave()
    {
        Vector3 to = leavePath.Peek() - transform.position; to.y = 0f;
        if (to.magnitude < 0.1f)
        {
            leavePath.Dequeue();
            if (leavePath.Count == 0) gameObject.SetActive(false);
            return;
        }
        // Straight out (the open door leaves would stop the usual obstacle check).
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 8f);
        transform.position += to.normalized * Mathf.Min(bodyLen * runSpeed * 1.4f * Time.deltaTime, to.magnitude);
    }

    // ---------------- animated body ----------------

    static GameObject animatedSource;
    static bool searchedSource;

    /// <summary>A cat with bones and an Animator (the briefing-room display cats).</summary>
    static GameObject AnimatedSource()
    {
        if (animatedSource != null || searchedSource) return animatedSource;
        searchedSource = true;
        foreach (var bc in FindObjectsByType<BriefingCat>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var a = bc.GetComponentInChildren<Animator>(true);
            if (a != null && a.runtimeAnimatorController != null) { animatedSource = bc.gameObject; break; }
        }
        if (animatedSource == null) Debug.LogWarning("[CatAI] 找不到準備室有動畫的貓（BriefingCat），救援貓維持不會動的模型");
        return animatedSource;
    }

    void GiveAnimatedBody()
    {
        var src = AnimatedSource();
        if (src == null || rends == null || rends.Length == 0) return;
        Bounds b0 = rends[0].bounds;
        foreach (var r in rends) b0.Encapsulate(r.bounds);

        // The original fur texture, so each cat keeps its own look.
        Texture fur = null;
        foreach (var r in rends)
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || CompanionCat.IsEye(m, r)) continue;
                var t = CompanionCat.BaseTex(m, out _);
                if (t != null && CompanionCat.IsBodyAtlas(t)) { fur = t; break; }
            }
            if (fur != null) break;
        }

        // Copy under an inactive holder so none of its scripts wake up, then strip them.
        var holder = new GameObject("CatBody_Holder");
        holder.SetActive(false);
        var copy = Instantiate(src, holder.transform);
        copy.name = "AnimatedBody";
        foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        foreach (var c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (var a in copy.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        copy.transform.SetParent(null, true);
        Destroy(holder);

        // Same size and place as the still model (the display cats are giant), facing the same way.
        copy.transform.rotation = transform.rotation;
        var newRends = copy.GetComponentsInChildren<Renderer>(true);
        if (newRends.Length == 0) { Destroy(copy); return; }
        Bounds b1 = BoundsOf(newRends);
        if (b1.size.y > 0.01f) copy.transform.localScale *= b0.size.y / b1.size.y;
        b1 = BoundsOf(newRends);
        copy.transform.position += new Vector3(b0.center.x - b1.center.x, b0.min.y - b1.min.y, b0.center.z - b1.center.z);
        copy.transform.SetParent(transform, true);

        if (fur != null)
            foreach (var r in newRends)
            {
                var mats = r.materials; // copies: the display cats keep theirs
                foreach (var m in mats)
                {
                    if (m == null || CompanionCat.IsEye(m, r)) continue;
                    var t = CompanionCat.BaseTex(m, out string prop);
                    if (t != null && t != fur && CompanionCat.IsBodyAtlas(t)) m.SetTexture(prop, fur);
                }
                r.materials = mats;
            }

        foreach (var r in rends) if (r != null) r.enabled = false; // hide the still model
        rends = newRends;
        foreach (var smr in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
        anim = copy.GetComponentInChildren<Animator>(true);
        if (anim != null)
        {
            anim.applyRootMotion = false; // we move it ourselves
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        obstacleRenderers = null; // the hidden mesh must not count as an obstacle any more
    }

    static Bounds BoundsOf(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // ---------------- finding room for the cat ----------------

    /// <summary>
    /// The nearest point to `feet` (searching outwards up to maxRadius) where the cat fits:
    /// ground under it, no colliders and no visible meshes (table tops, door frames) in its space.
    /// </summary>
    Vector3 FindClearSpot(Vector3 feet, float maxRadius)
    {
        feet = SnapToGround(feet);
        if (IsClear(feet)) return feet;
        float step = Mathf.Max(0.1f, bodyLen * 0.4f);
        for (float rad = step; rad <= maxRadius; rad += step)
        {
            int n = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * rad / step));
            float a0 = Random.Range(0f, 360f);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = feet + Quaternion.Euler(0f, a0 + i * 360f / n, 0f) * Vector3.forward * rad;
                p = SnapToGround(p);
                if (IsClear(p)) return p;
            }
        }
        Debug.LogWarning($"[CatAI] {name}：附近找不到空位，放在原位 {feet}");
        return feet;
    }

    Vector3 SnapToGround(Vector3 p)
    {
        // Nearest walkable surface under p, not counting the player, cats or the cat itself.
        float best = float.MaxValue; Vector3 point = p;
        foreach (var hit in Physics.RaycastAll(p + Vector3.up * bodyH, Vector3.down, bodyH * 2.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (IsOwnOrCat(hit.collider.transform) || hit.normal.y < 0.5f) continue;
            var gm = GameManager.Instance;
            if (gm != null && gm.player != null && hit.collider.transform.IsChildOf(gm.player)) continue;
            if (hit.distance < best) { best = hit.distance; point = hit.point; }
        }
        return point;
    }

    /// <summary>Height of the floor under someone (lowest point of their solid colliders, else a ray down).</summary>
    float FeetOf(Transform who)
    {
        float y = float.MaxValue;
        foreach (var c in who.GetComponentsInChildren<Collider>())
            if (c.enabled && !c.isTrigger) y = Mathf.Min(y, c.bounds.min.y);
        if (y < float.MaxValue) return y;
        foreach (var hit in Physics.RaycastAll(who.position + Vector3.up * 0.1f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore))
            if (!IsOwnOrCat(hit.collider.transform) && !hit.collider.transform.IsChildOf(who)) y = Mathf.Min(y, who.position.y - hit.distance + 0.1f);
        return y < float.MaxValue ? y : who.position.y;
    }

    bool IsOwnOrCat(Transform t) => t.IsChildOf(transform) || t.GetComponentInParent<CatAI>() != null ||
                                    t.GetComponentInParent<InteractionController>() != null;

    bool IsClear(Vector3 feet)
    {
        // Ground under it, at about the same height.
        if (!Physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, out RaycastHit g, 0.6f, ~0, QueryTriggerInteraction.Ignore) ||
            Mathf.Abs(g.point.y - feet.y) > 0.15f)
            return false;

        float r = bodyLen * 0.5f;
        float lift = Mathf.Max(0.03f, bodyH * 0.12f);   // ignore the floor and rugs
        // Colliders.
        Vector3 a = feet + Vector3.up * (r + lift), b = feet + Vector3.up * Mathf.Max(r + lift + 0.01f, bodyH * 1.15f - r);
        foreach (var c in Physics.OverlapCapsule(a, b, r, ~0, QueryTriggerInteraction.Ignore))
            if (!IsOwnOrCat(c.transform)) return false;
        // Visible meshes without colliders (table tops, frames, decoration).
        var box = new Bounds(feet + Vector3.up * (lift + bodyH * 0.6f), new Vector3(r * 2f, bodyH * 1.2f, r * 2f));
        foreach (var rr in ObstacleRenderers())
            if (rr != null && rr.enabled && rr.gameObject.activeInHierarchy && rr.bounds.Intersects(box) && !IsOwnOrCat(rr.transform))
                return false;
        return true;
    }

    /// <summary>Meshes that block a cat (also used by CompanionCat).</summary>
    internal static List<Renderer> ObstacleRenderers()
    {
        if (obstacleRenderers != null) return obstacleRenderers;
        obstacleRenderers = new List<Renderer>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            // A mesh whose own collider covers all of it (walls, floors) is already handled exactly by
            // the physics check, and a wall's box would be far too big. Keep meshes with no collider,
            // or only a partial one (a table whose collider is just the leg/base, not the top).
            Bounds b = r.bounds;
            var own = r.GetComponent<Collider>();
            if (own != null)
            {
                Bounds cb = own.bounds; cb.Expand(0.05f);
                if (cb.Contains(b.min) && cb.Contains(b.max)) continue;
            }
            // Skip flat things (floors, ceilings, zone planes, floor markers, rugs) and room-sized
            // meshes (a whole set of walls in one mesh: its box would cover the entire room).
            if (b.size.y < 0.02f) continue;
            if (b.size.x > 12f && b.size.z > 12f) continue;
            if (b.size.x > 4f && b.size.z > 4f && b.size.y > 2f) continue;
            obstacleRenderers.Add(r);
        }
        return obstacleRenderers;
    }

    void PlayAnim(int stateHash, int fallbackHash = 0)
    {
        if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return;
        if (anim.HasState(0, stateHash)) anim.CrossFade(stateHash, 0.2f, 0);
        else if (fallbackHash != 0 && anim.HasState(0, fallbackHash)) anim.CrossFade(fallbackHash, 0.2f, 0);
    }

    // ---------------- meow synthesis ----------------

    // Additive "voice": harmonics of f0 shaped by two formants (the vowel), plus noise.
    static float Voice(float phase, float f0, float f1, float f2, int harmonics,
                       float bw1 = 420f, float bw2 = 700f, float maxFreq = 9000f, float floor = 0.06f)
    {
        float s = 0f;
        for (int h = 1; h <= harmonics; h++)
        {
            float fh = f0 * h;
            if (fh > maxFreq) break;
            float w = Mathf.Exp(-Mathf.Pow((fh - f1) / bw1, 2f)) + 0.75f * Mathf.Exp(-Mathf.Pow((fh - f2) / bw2, 2f)) + floor / h;
            s += w * Mathf.Sin(phase * h);
        }
        return s;
    }

    static AudioClip Finish(string name, float[] data, int rate)
    {
        float peak = 0.0001f;
        foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < data.Length; i++) data[i] *= 0.9f / peak;
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>
    /// Fierce, terrified yowl ("RRAAOOWW-rrr"), ~1.6-1.9 s: swells in while the pitch climbs from
    /// ~650 to ~760 Hz, holds there loud, bright and raspy (lots of energy above 4 kHz), slides down to
    /// ~580 Hz as it fades, then ends in a quieter, darker tail falling from ~480 to ~400 Hz.
    /// </summary>
    static AudioClip MakePanicYowl(string name, int seed)
    {
        const int rate = 44100;
        var rng = new System.Random(seed);
        float R() => (float)rng.NextDouble();
        float dur = 1.6f + R() * 0.3f;
        float fStart = 630f + R() * 40f, fPeak = 740f + R() * 40f, fMid = 570f + R() * 30f, fEnd = 390f + R() * 20f;
        float tail = dur - 0.42f;
        int n = (int)(rate * dur);
        var data = new float[n];
        float phase = 0f, hp = 0f, lp = 0f, lastNoise = 0f;
        for (int i = 0; i < n; i++)
        {
            float sec = i / (float)rate;
            float f0 = sec < 0.5f ? Mathf.Lerp(fStart, fPeak, Mathf.SmoothStep(0f, 1f, sec / 0.5f))
                     : sec < 0.85f ? fPeak
                     : sec < tail ? Mathf.Lerp(fPeak, fMid, Mathf.SmoothStep(0f, 1f, (sec - 0.85f) / (tail - 0.85f)))
                     : Mathf.Lerp(480f, fEnd, (sec - tail) / 0.42f);
            f0 *= 1f + 0.015f * (R() * 2f - 1f);                                      // jitter: rough voice
            phase += 2f * Mathf.PI * f0 / rate;

            float loud = Mathf.Clamp01((tail - sec) / 0.3f);                          // 1 = main cry, 0 = tail
            float f2Main = Mathf.Lerp(3200f, 4000f, Mathf.Clamp01(sec / 0.6f)) - Mathf.Lerp(0f, 900f, Mathf.Clamp01((sec - 0.9f) / 0.6f));
            float f1 = Mathf.Lerp(900f, 1500f, loud), f2 = Mathf.Lerp(1700f, f2Main, loud);
            float voiced = Voice(phase, f0, f1, f2, 16, 600f, 900f, 10000f, 0.08f) * (1f + 0.3f * Mathf.Sin(phase * 0.5f)); // subharmonic rasp

            // Hiss pulsing with the voice: the harsh, "angry" part of the cry.
            float white = R() * 2f - 1f;
            hp = 0.5f * (hp + white - lastNoise); lastNoise = white;
            lp += 0.55f * (hp - lp);
            float hiss = lp * (0.55f + 0.45f * Mathf.Sin(phase)) * 1.4f * loud;

            float env = Mathf.Lerp(0.05f, 1f, Mathf.SmoothStep(0f, 1f, sec / 0.6f))
                      * (sec < 0.9f ? 1f : Mathf.Lerp(1f, 0.5f, (sec - 0.9f) / 0.45f));
            if (sec >= tail - 0.05f) env = Mathf.Lerp(0.45f, 0.22f, (sec - tail + 0.05f) / 0.15f);
            env *= Mathf.Clamp01((dur - sec) / 0.08f) * Mathf.Clamp01(sec / 0.15f);
            data[i] = (voiced * 0.7f + hiss) * env;
        }
        return Finish(name, data, rate);
    }

    /// <summary>
    /// Whiny, sulky mew ("mew~~"): a clean, long tone sliding slowly from ~430 Hz to ~360 Hz,
    /// with a slight waver, loud at the start and fading out (~1-1.7 s).
    /// </summary>
    static AudioClip MakeWhine(string name, int seed)
    {
        const int rate = 44100;
        var rng = new System.Random(seed);
        float dur = 1.0f + (float)rng.NextDouble() * 0.7f;
        float fStart = 420f + (float)rng.NextDouble() * 30f, fEnd = fStart * (0.84f + (float)rng.NextDouble() * 0.04f);
        int n = (int)(rate * dur);
        var data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float sec = i / (float)rate, t = i / (float)n;
            float f0 = Mathf.Lerp(fStart, fEnd, t) * (1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 5f * sec));
            phase += 2f * Mathf.PI * f0 / rate;
            float f1 = Mathf.Lerp(950f, 800f, t), f2 = Mathf.Lerp(2000f, 1600f, t);
            float s = Voice(phase, f0, f1, f2, 12) + 0.015f * ((float)rng.NextDouble() * 2f - 1f);
            float env = Mathf.Clamp01(sec / 0.06f) * Mathf.Lerp(1f, 0.25f, Mathf.Clamp01((t - 0.2f) / 0.8f)) * Mathf.Clamp01((n - i) / (rate * 0.08f));
            data[i] = s * env;
        }
        return Finish(name, data, rate);
    }
}
