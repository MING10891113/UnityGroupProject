using UnityEngine;

/// <summary>
/// A pet cat that keeps the player company during the shift (營業中): it trots along beside the
/// player, sits down when they stop and now and then gives a little meow (real meows recorded by the
/// team, Resources/CatMeows). When the fire alarm goes off it gets scared and runs away.
/// Added by GameManager at start; its body is a copy of one of the scene's cats (CatAI and colliders
/// removed, so it is not one of the cats to rescue, does not block anything and is not on the map).
/// </summary>
public class CompanionCat : MonoBehaviour
{
    [Tooltip("跟在玩家的右後方：x = 往右，y = 往後（公尺，會乘上場景比例）")]
    public Vector2 followOffset = new Vector2(0.85f, 0.55f);
    public float walkSpeed = 1.3f;
    public float runSpeed = 4.2f;
    [Tooltip("離玩家超過這個距離（或卡住）就直接跳到玩家旁邊")]
    public float teleportDistance = 9f;
    public Vector2 meowGap = new Vector2(7f, 14f);
    [Range(0f, 1f)] public float meowVolume = 0.8f;
    public float fleeSeconds = 2.5f;

    GameManager gm;
    Transform player, eye, body;
    Collider[] playerCols;
    Animator anim;
    AudioSource voice;
    AudioClip[] meows;
    float k = 1.4f, feetOffset, nextMeow, stuckTime, fleeUntil, lastTarget;
    bool shown, fled;
    int animState;

    static readonly int IdleHash = Animator.StringToHash("Idle");
    static readonly int WalkHash = Animator.StringToHash("Walk");
    static readonly int RunHash = Animator.StringToHash("Run");
    static readonly int SitHash = Animator.StringToHash("Sitting_Idle");

    /// <summary>Make the companion from a copy of <paramref name="source"/>'s body.</summary>
    public static CompanionCat Create(CatAI source, float sceneScale)
    {
        if (source == null) return null;
        // Copy it under an inactive holder so none of the copy's scripts wake up, then strip them.
        var holder = new GameObject("CompanionCat_Holder");
        holder.SetActive(false);
        var copy = Instantiate(source.gameObject, holder.transform);
        copy.name = "CompanionCat";
        foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        foreach (var c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (var a in copy.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        copy.transform.SetParent(null, true);
        Destroy(holder);
        copy.AddComponent<HideFromMiniMap>();
        var cc = copy.AddComponent<CompanionCat>();
        cc.k = sceneScale;
        copy.SetActive(true);
        return cc;
    }

    void Awake()
    {
        body = transform;
        anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false; // we move it ourselves
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            float minY = float.MaxValue;
            foreach (var r in rs) minY = Mathf.Min(minY, r.bounds.min.y);
            feetOffset = transform.position.y - minY;
        }
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 1f;
        voice.rolloffMode = AudioRolloffMode.Logarithmic;
        voice.minDistance = 2.5f;
        voice.maxDistance = 30f;
        voice.dopplerLevel = 0f;
        meows = Resources.LoadAll<AudioClip>("CatMeows");
        SetVisible(false);
    }

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null) player = gm.player;
        if (player != null)
        {
            playerCols = player.GetComponentsInChildren<Collider>();
            var cam = player.GetComponentInChildren<Camera>();
            if (cam != null) eye = cam.transform;
        }
    }

    void SetVisible(bool on)
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = on;
        if (anim != null) anim.enabled = on;
    }

    void Update()
    {
        if (gm == null || player == null) return;
        bool shift = !gm.InBriefing && !gm.FireStarted && gm.State == GameManager.GameState.Playing;

        if (!shown)
        {
            if (!shift) return;
            shown = true;
            Teleport(FollowPoint());
            SetVisible(true);
            Meow(1f);
        }

        if (fled) return;
        if (gm.FireStarted || gm.State != GameManager.GameState.Playing)
        {
            // Alarm! Scared: run away from the player, then it is gone.
            if (fleeUntil <= 0f) { fleeUntil = Time.time + fleeSeconds; Meow(1.25f); }
            Vector3 away = Flat(body.position - player.position);
            if (away.sqrMagnitude < 0.01f) away = -player.forward;
            MoveTowards(body.position + away.normalized * 3f * k, runSpeed * 1.3f * k);
            if (Time.time >= fleeUntil) { fled = true; SetVisible(false); }
            return;
        }

        Vector3 target = FollowPoint();
        float dist = Flat(target - body.position).magnitude;
        float playerDist = Flat(player.position - body.position).magnitude;
        if (playerDist > teleportDistance * k || stuckTime > 1.5f) { Teleport(target); stuckTime = 0f; return; }

        if (dist > 0.25f * k)
        {
            float speed = dist > 2.2f * k ? runSpeed * k : Mathf.Lerp(walkSpeed * 0.6f, walkSpeed, dist / (1.5f * k)) * k;
            if (!MoveTowards(target, speed)) stuckTime += Time.deltaTime; else stuckTime = 0f;
            PlayAnim(speed > walkSpeed * k * 1.2f ? RunHash : WalkHash, WalkHash);
            lastTarget = Time.time;
        }
        else
        {
            stuckTime = 0f;
            // Stopped next to the player: face the way they look, sit after a moment.
            Vector3 f = Flat(player.forward);
            if (f.sqrMagnitude > 0.01f)
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(f), Time.deltaTime * 3f);
            PlayAnim(Time.time - lastTarget > 2f ? SitHash : IdleHash, IdleHash);
        }

        if (Time.time >= nextMeow) Meow(1f);
    }

    Vector3 FollowPoint()
    {
        Vector3 fwd = Flat(player.forward).normalized, right = Flat(player.right).normalized;
        if (fwd.sqrMagnitude < 0.01f) { fwd = Vector3.forward; right = Vector3.right; }
        Vector3 p = player.position + (right * followOffset.x - fwd * followOffset.y) * k;
        // Not inside a wall: if the side spot is blocked, stay right behind the player.
        if (Blocked(player.position, p)) p = player.position - fwd * followOffset.y * k;
        if (Blocked(player.position, p)) p = player.position;
        return p;
    }

    /// <summary>Walk towards p; false if a wall or furniture is in the way.</summary>
    bool MoveTowards(Vector3 p, float speed)
    {
        Vector3 to = Flat(p - body.position);
        if (to.sqrMagnitude < 0.0001f) return true;
        Vector3 step = to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
        Vector3 next = body.position + step;
        body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(to.normalized), Time.deltaTime * 10f);
        if (Blocked(body.position, next + step.normalized * 0.2f * k)) return false;
        float floor;
        if (!FloorAt(next, CatFeetY(), out floor)) return false;
        next.y = floor + feetOffset;
        body.position = next;
        return true;
    }

    void Teleport(Vector3 p)
    {
        if (FloorAt(p, PlayerFeetY(), out float floor)) p.y = floor + feetOffset;
        else p.y = body.position.y;
        Vector3 f = Flat(player.forward);
        body.SetPositionAndRotation(p, f.sqrMagnitude > 0.01f ? Quaternion.LookRotation(f) : body.rotation);
    }

    bool Blocked(Vector3 from, Vector3 to)
    {
        float y = (from == player.position ? PlayerFeetY() : CatFeetY()) + 0.25f * k;
        Vector3 a = Flat(from) + Vector3.up * y, b = Flat(to) + Vector3.up * y;
        foreach (var hit in Physics.RaycastAll(a, b - a, (b - a).magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!IsPlayer(hit.collider) && hit.collider.attachedRigidbody == null) return true;
        return false;
    }

    float CatFeetY() => body.position.y - feetOffset;

    float PlayerFeetY()
    {
        float y = float.MaxValue;
        if (playerCols != null)
            foreach (var c in playerCols) if (c != null && !c.isTrigger) y = Mathf.Min(y, c.bounds.min.y);
        return y == float.MaxValue ? player.position.y : y;
    }

    /// <summary>The floor under p near height refY (ignores table tops and chairs above it).</summary>
    bool FloorAt(Vector3 p, float refY, out float y)
    {
        y = 0f;
        float top = refY + 1.5f * k, best = float.MinValue;
        foreach (var hit in Physics.RaycastAll(new Vector3(p.x, top, p.z), Vector3.down, 3f * k, ~0, QueryTriggerInteraction.Ignore))
        {
            if (IsPlayer(hit.collider) || hit.normal.y < 0.6f) continue;
            if (hit.point.y > refY + 0.3f * k) continue; // table tops, chairs: not the floor
            if (hit.point.y > best) best = hit.point.y;
        }
        if (best == float.MinValue) return false;
        y = best;
        return true;
    }

    bool IsPlayer(Collider c)
    {
        if (playerCols == null) return false;
        foreach (var pc in playerCols) if (pc == c) return true;
        return false;
    }

    void Meow(float pitch)
    {
        nextMeow = Time.time + Random.Range(meowGap.x, meowGap.y);
        if (meows == null || meows.Length == 0 || voice == null) return;
        voice.pitch = pitch * Random.Range(0.95f, 1.06f);
        voice.PlayOneShot(meows[Random.Range(0, meows.Length)], meowVolume);
    }

    void PlayAnim(int stateHash, int fallbackHash)
    {
        if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return;
        int h = anim.HasState(0, stateHash) ? stateHash : (anim.HasState(0, fallbackHash) ? fallbackHash : 0);
        if (h == 0 || h == animState) return;
        animState = h;
        anim.CrossFade(h, 0.2f, 0);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
