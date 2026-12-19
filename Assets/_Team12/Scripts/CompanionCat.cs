using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A pet cat that keeps the player company during the shift (營業中): it stays in front of the
/// player, on the left or right side of the view (where you can see it without looking down),
/// now and then wanders to another spot in that area, sits down and gives a little meow (real meows recorded by the
/// team, Resources/CatMeows). When the fire alarm goes off it gets scared and runs away.
/// Added by GameManager at start; its body is a copy of the briefing-room DisplayCat (the cat model with
/// bones and Walk / Run / Idle / Sitting_Idle animations), shrunk to the size of the rescue cats; scripts
/// and colliders removed, so it is not one of the cats to rescue, does not block anything and is not on the map.
/// It keeps its whole body out of walls, counters, stoves and tables (colliders and visible meshes).
/// </summary>
public class CompanionCat : MonoBehaviour
{
    [Tooltip("貓咪在玩家前方多遠（公尺，最小～最大，會乘上場景比例）")]
    public Vector2 aheadRange = new Vector2(2.2f, 3.6f);
    [Tooltip("貓咪在視線左邊或右邊多遠（公尺，最小～最大，會乘上場景比例）")]
    public Vector2 sideRange = new Vector2(1.0f, 1.8f);
    [Tooltip("每隔幾秒在視野範圍內換個位置（秒，最小～最大）")]
    public Vector2 repositionGap = new Vector2(4f, 8f);
    public float walkSpeed = 1.3f;
    public float runSpeed = 6f;
    [Tooltip("離玩家超過這個距離（或卡住）就直接跳到玩家旁邊")]
    public float teleportDistance = 9f;
    public Vector2 meowGap = new Vector2(7f, 14f);
    [Range(0f, 1f)] public float meowVolume = 0.8f;
    public float fleeSeconds = 2.5f;

    /// <summary>Optional fur texture for the companion only (same layout as cat_5_Atlas_4K_Base_color).</summary>
    public const string CoatTexturePath = "CompanionCat/CoatBaseColor";

    GameManager gm;
    Transform player, eye, body;
    Collider[] playerCols;
    Animator anim;
    AudioSource voice;
    AudioClip[] meows;
    float k = 1.4f, feetOffset, nextMeow, stuckTime, fleeUntil, lastTarget;
    float bodyLen = 0.6f, bodyH = 0.4f;
    int stuckCount;
    Vector3 cachedSpot; float cachedUntil;
    bool shown, fled, settled;
    float spotSide = 1f, spotAhead, spotOut, nextSpot;
    int animState;

    static readonly int IdleHash = Animator.StringToHash("Idle");
    static readonly int WalkHash = Animator.StringToHash("Walk");
    static readonly int RunHash = Animator.StringToHash("Run");
    static readonly int SitHash = Animator.StringToHash("Sitting_Idle");

    /// <summary>
    /// Make the companion. Its body is a copy of <paramref name="animatedSource"/> (a cat with bones and
    /// an Animator, e.g. the briefing-room DisplayCat, so it really walks, runs and sits), scaled to the
    /// size of <paramref name="sizeRef"/> (a rescue cat). Without an animated cat it copies sizeRef itself.
    /// </summary>
    public static CompanionCat Create(GameObject animatedSource, CatAI sizeRef, float sceneScale) =>
        Create(animatedSource, sizeRef, sceneScale, Color.white);

    public static CompanionCat Create(GameObject animatedSource, CatAI sizeRef, float sceneScale, Color coatTint)
    {
        GameObject source = animatedSource != null ? animatedSource : (sizeRef != null ? sizeRef.gameObject : null);
        if (source == null) return null;
        // Copy it under an inactive holder so none of the copy's scripts wake up, then strip them.
        var holder = new GameObject("CompanionCat_Holder");
        holder.SetActive(false);
        var copy = Instantiate(source, holder.transform);
        copy.name = "CompanionCat";
        foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        foreach (var c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (var a in copy.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        copy.transform.SetParent(null, true);
        Destroy(holder);

        // Same size as the cats you rescue (the display cats in the briefing room are giant).
        if (animatedSource != null && sizeRef != null)
        {
            float want = HeightOf(sizeRef.gameObject), have = HeightOf(copy);
            if (want > 0.01f && have > 0.01f) copy.transform.localScale *= want / have;
        }
        var anim = copy.GetComponentInChildren<Animator>();
        if (anim != null) anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var smr in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;

        var coatTex = Resources.Load<Texture2D>(CoatTexturePath);
#if UNITY_EDITOR
        // In the editor, also try the file itself (in case Unity has not imported it as a Resources texture yet).
        if (coatTex == null)
            coatTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Team12/Resources/" + CoatTexturePath + ".jpg");
#endif
        if (coatTex == null) Debug.LogWarning($"[CompanionCat] 找不到毛色貼圖 Resources/{CoatTexturePath}，用原本的毛色" +
                                              "（在 Project 視窗找到 Assets/_Team12/Resources/CompanionCat/CoatBaseColor.jpg，按右鍵 Reimport）");
        ApplyCoat(copy, coatTex, coatTint);

        copy.AddComponent<HideFromMiniMap>();
        var cc = copy.AddComponent<CompanionCat>();
        cc.k = sceneScale;
        return cc;
    }

    /// <summary>
    /// Give the companion its own fur: swap the body colour texture (skin, shell fur and fur cards all
    /// use the same atlas) and/or tint it. Works on material copies, so the rescue cats and the display
    /// cats keep their own look. Only the eyes are left alone (note: in this cat model the material called
    /// "Whiskers" is used by the fur cards that cover the whole body, so it must be recoloured too).
    /// </summary>
    static void ApplyCoat(GameObject cat, Texture2D coat, Color tint)
    {
        bool tinted = tint != Color.white;
        if (coat == null && !tinted) return;
        int swapped = 0, total = 0;
        Texture original = null; // the body atlas; every body material shares it
        var log = new System.Text.StringBuilder();
        var renderers = cat.GetComponentsInChildren<Renderer>(true);
        var all = new List<(Renderer r, Material[] mats)>();
        foreach (var r in renderers) all.Add((r, r.materials)); // instances: only this cat changes
        if (coat != null)
            foreach (var (r, mats) in all)
                foreach (var m in mats)
                {
                    if (original != null) break;
                    if (m == null || IsEye(m, r)) continue;
                    var t = BaseTex(m, out _);
                    if (t != null && IsBodyAtlas(t)) original = t;
                }

        foreach (var (r, mats) in all)
        {
            foreach (var m in mats)
            {
                if (m == null) continue;
                total++;
                var t = BaseTex(m, out string prop);
                log.Append($"\n  {r.name} / {m.name} / {(t != null ? t.name : "-")}");
                if (IsEye(m, r)) { log.Append("（眼睛，不換）"); continue; }
                if (coat != null && t != null && (t == original || IsBodyAtlas(t)))
                {
                    m.SetTexture(prop, coat); swapped++; log.Append(" → 換");
                }
                if (tinted) MulColors(m, tint);
            }
            r.materials = mats;
        }
        if (coat != null && swapped == 0)
        {
            // Couldn't find the body atlas: at least turn the coat blue-grey with a colour multiplier.
            var fallback = new Color(0.62f, 0.68f, 0.78f);
            foreach (var (r, mats) in all)
            {
                foreach (var m in mats) if (m != null && !IsEye(m, r)) MulColors(m, fallback);
                r.materials = mats;
            }
            Debug.LogWarning($"[CompanionCat] 找不到原本的毛色貼圖，改用藍灰色倍率。材質清單：{log}");
        }
        else
            Debug.Log($"[CompanionCat] 陪伴貓咪換毛色：{swapped}/{total} 個材質換成 {(coat != null ? coat.name : "（只套倍率）")}{log}");
    }

    internal static bool IsEye(Material m, Renderer r)
    {
        string n = (m.name + " " + r.name).ToLowerInvariant();
        return n.Contains("eye") || n.Contains("sclera") || n.Contains("iris");
    }

    internal static Texture BaseTex(Material m, out string prop)
    {
        foreach (var p in new[] { "_BaseMap", "_MainTex" })
            if (m.HasProperty(p) && m.GetTexture(p) != null) { prop = p; return m.GetTexture(p); }
        prop = null;
        return null;
    }

    internal static bool IsBodyAtlas(Texture t)
    {
        string n = t.name.ToLowerInvariant();
        return n.Contains("base_color") || n.Contains("basecolor") || n.Contains("albedo");
    }

    static void MulColors(Material m, Color c)
    {
        foreach (var prop in new[] { "_BaseColor", "_Color", "_RootColor", "_TipColor" })
            if (m.HasProperty(prop)) m.SetColor(prop, m.GetColor(prop) * c);
    }

    static float HeightOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b.size.y;
    }

    void Awake()
    {
        body = transform;
        anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false; // we move it ourselves
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            feetOffset = transform.position.y - b.min.y;
            bodyLen = Mathf.Max(0.1f, Mathf.Max(b.size.x, b.size.z));
            bodyH = Mathf.Max(0.1f, b.size.y);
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
            PlayAnim(RunHash, WalkHash);
            if (anim != null) anim.speed = 1.5f;
            if (Time.time >= fleeUntil) { fled = true; SetVisible(false); }
            return;
        }

        Vector3 target = FollowPoint();
        float dist = Flat(target - body.position).magnitude;
        float playerDist = Flat(player.position - body.position).magnitude;
        if (playerDist > teleportDistance * k) { Teleport(target); return; }
        if (stuckTime > 0.8f)
        {
            // Something is in the way (counter, stove, table): try another spot; if that fails too, hop over.
            stuckTime = 0f;
            if (++stuckCount >= 3) { Teleport(target); stuckCount = 0; }
            else { PickSpot(); cachedUntil = 0f; }
            return;
        }

        // Once it has sat down it only gets up again when the spot moved a fair bit (no shuffling on every small turn).
        if (dist > (settled ? 0.9f : 0.25f) * k)
        {
            float speed = dist > 2.2f * k ? runSpeed * k : Mathf.Lerp(walkSpeed * 0.6f, walkSpeed, dist / (1.5f * k)) * k;
            if (!MoveTowards(target, speed)) stuckTime += Time.deltaTime; else { stuckTime = 0f; if (dist < 0.5f * k) stuckCount = 0; }
            bool running = speed > walkSpeed * k * 1.2f;
            PlayAnim(running ? RunHash : WalkHash, WalkHash);
            // Legs keep pace with how fast it actually moves (no sliding / moonwalking).
            if (anim != null) anim.speed = Mathf.Clamp(speed / ((running ? runSpeed * 0.75f : walkSpeed) * k), 0.6f, 1.8f);
            lastTarget = Time.time;
            settled = false;
        }
        else
        {
            stuckTime = 0f;
            settled = true;
            // Stopped next to the player: face the way they look, sit after a moment.
            // Stopped in front of the player: turn to look at them.
            Vector3 f = Flat(player.position - body.position);
            if (f.sqrMagnitude > 0.01f)
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(f), Time.deltaTime * 3f);
            if (anim != null) anim.speed = 1f;
            PlayAnim(Time.time - lastTarget > 2f ? SitHash : IdleHash, IdleHash);
        }

        if (Time.time >= nextMeow) Meow(1f);
    }

    void PickSpot()
    {
        spotSide = Random.value < 0.5f ? -1f : 1f;
        spotAhead = Random.Range(aheadRange.x, aheadRange.y);
        spotOut = Random.Range(sideRange.x, sideRange.y);
        nextSpot = Time.time + Random.Range(repositionGap.x, repositionGap.y);
    }

    /// <summary>Where the cat should be: ahead of the player, left or right of where they look.</summary>
    Vector3 FollowPoint()
    {
        // The free-space checks are not free: work the spot out a few times a second.
        if (Time.time < cachedUntil && spotAhead > 0f && Time.time < nextSpot) return cachedSpot;
        cachedSpot = FindFollowPoint();
        cachedUntil = Time.time + 0.2f;
        return cachedSpot;
    }

    Vector3 FindFollowPoint()
    {
        if (spotAhead <= 0f || Time.time >= nextSpot) PickSpot();
        Vector3 look = eye != null ? eye.forward : player.forward;
        Vector3 fwd = Flat(look);
        if (fwd.sqrMagnitude < 0.01f) fwd = Flat(player.forward);
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
        // Try the chosen side, then the other side, then closer in (narrow corridors), then straight ahead.
        foreach (float scale in new[] { 1f, 0.7f, 0.45f })
            foreach (float side in new[] { spotSide, -spotSide })
            {
                Vector3 p = player.position + (fwd * spotAhead * scale + right * side * spotOut * scale) * k;
                if (!Blocked(player.position, p) && SpotFree(p, PlayerFeetY())) { spotSide = side; return p; }
            }
        Vector3 ahead = player.position + fwd * aheadRange.x * 0.6f * k;
        if (!Blocked(player.position, ahead) && SpotFree(ahead, PlayerFeetY())) return ahead;
        return body.position; // nowhere free in view: stay where it is
    }

    /// <summary>
    /// Is there room for the whole cat standing at p (on the floor near height refY)? Checks colliders
    /// and also visible meshes without colliders (counter tops, stoves, table tops, decoration).
    /// </summary>
    bool SpotFree(Vector3 p, float refY)
    {
        if (!FloorAt(p, refY, out float floor)) return false;
        Vector3 feet = new Vector3(p.x, floor, p.z);
        float r = bodyLen * 0.5f;
        float lift = Mathf.Max(0.03f, bodyH * 0.12f);   // ignore the floor itself and rugs
        Vector3 a = feet + Vector3.up * (r + lift), b = feet + Vector3.up * Mathf.Max(r + lift + 0.01f, bodyH * 1.1f - r);
        foreach (var c in Physics.OverlapCapsule(a, b, r, ~0, QueryTriggerInteraction.Ignore))
            if (!IsPlayer(c) && c.attachedRigidbody == null) return false;
        var box = new Bounds(feet + Vector3.up * (lift + bodyH * 0.55f), new Vector3(r * 2f, bodyH * 1.1f, r * 2f));
        foreach (var rr in CatAI.ObstacleRenderers())
        {
            if (rr == null || !rr.enabled || !rr.gameObject.activeInHierarchy || !rr.bounds.Intersects(box)) continue;
            Transform t = rr.transform;
            if (t.IsChildOf(transform) || t.IsChildOf(player) || t.GetComponentInParent<CatAI>() != null) continue;
            if (t.GetComponentInParent<Rigidbody>() != null) continue; // plates and things you carry
            return false;
        }
        return true;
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
        // The whole body must fit there (but let it walk out if it is already squeezed in somewhere).
        if (!SpotFree(next, CatFeetY()) && SpotFree(body.position, CatFeetY())) return false;
        next.y = floor + feetOffset;
        body.position = next;
        return true;
    }

    void Teleport(Vector3 p)
    {
        // Never land inside a counter or a table: look for a free spot around p (then around the player).
        float refY = PlayerFeetY();
        if (!SpotFree(p, refY))
        {
            bool found = false;
            foreach (var center in new[] { p, player.position })
            {
                for (float rad = 0.4f * k; rad <= 2.5f * k && !found; rad += 0.4f * k)
                    for (int i = 0; i < 10 && !found; i++)
                    {
                        Vector3 q = center + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * rad;
                        if (SpotFree(q, refY) && !Blocked(player.position, q)) { p = q; found = true; }
                    }
                if (found) break;
            }
            if (!found) return; // nowhere to go: stay put
        }
        if (FloorAt(p, refY, out float floor)) p.y = floor + feetOffset;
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
