using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shift task: put the given item down (Q) in the frame on the table top of this zone.
///   "端菜" : the food plate from the kitchen pass -> the dining-area table zone.
///   "收桌" : the dirty plate from the VIP table  -> the kitchen return zone.
/// The green floor marker shows where to go. While the player carries the item, a glowing
/// square frame shows the spot on the table. Aiming at the frame (or holding the plate over it)
/// and pressing E (or Q) sets the plate down neatly in it; dropped anywhere else it just falls (and may
/// land on the floor). Only a plate inside the frame counts.
/// Everything hides once the task is done or the fire starts.
/// </summary>
public class TaskDropZone : MonoBehaviour
{
    public string taskName = "工作";
    public HoldableItem requiredItem;
    public Vector3 size = new Vector3(3f, 2.5f, 3f);
    public GameObject marker;

    [Tooltip("Within this distance (m, flat) of the frame the hint asks you to aim at it. 0 = from the zone size.")]
    public float snapRadius = 0f;

    public bool Done { get; private set; }

    static readonly List<TaskDropZone> all = new List<TaskDropZone>();
    /// <summary>Every task zone in the scene (used by the ground guide line).</summary>
    public static IReadOnlyList<TaskDropZone> All => all;

    Transform frame;
    Material frameMat;
    Color frameColor = new Color(0.25f, 1f, 0.4f, 0.9f);
    Vector3 surface;        // centre of the frame, on the table top
    float half;             // half the frame's width
    float k = 1f;           // scene scale (the zone is 3k wide)
    bool frameTried;

    void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    void OnDisable() { all.Remove(this); }

    void Start()
    {
        k = Mathf.Max(0.1f, size.x / 3f);
        if (snapRadius <= 0f) snapRadius = 1.8f * k;
        if (requiredItem != null && requiredItem.GetComponent<Rigidbody>() != null &&
            requiredItem.GetComponent<PorcelainSound>() == null)
            requiredItem.gameObject.AddComponent<PorcelainSound>();
    }

    /// <summary>Finds the table top in the middle of the zone and draws a square outline on it.</summary>
    void BuildFrame()
    {
        Vector3 c = transform.position;
        surface = c;
        float yaw = 0f;
        float best = float.MinValue;
        bool bestVisible = false;
        string hitName = "";
        var hits = Physics.RaycastAll(c + Vector3.up * size.y, Vector3.down, size.y + 0.5f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            float above = h.point.y - c.y;
            if (above < 0.35f * k || above > 1.3f * k || h.normal.y < 0.85f) continue;
            if (h.collider.GetComponentInParent<HoldableItem>() != null) continue;
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;
            if (h.collider.GetComponentInParent<NPCEvacuate>() != null || h.collider.GetComponentInParent<CatAI>() != null) continue;
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue;
            if (h.collider.GetComponentInParent<InteractionController>() != null) continue;
            // The highest flat surface at table height (a table top, not a chair seat under it).
            // Prefer surfaces you can see (a collider whose mesh top is right there), not invisible blockers.
            bool visible = HasVisibleTop(h.collider, h.point);
            if ((visible && !bestVisible) || (visible == bestVisible && h.point.y > best))
            {
                best = h.point.y; bestVisible = visible; surface = h.point;
                yaw = h.collider.transform.eulerAngles.y; hitName = h.collider.name;
            }
        }
        // No table top found: keep the old behaviour (anywhere in the zone counts, no frame).
        if (best == float.MinValue)
        {
            Debug.LogWarning($"[TaskDropZone] {taskName}：區域中心下方找不到桌面，改用整個綠色區域判定");
            return;
        }
        Debug.Log($"[TaskDropZone] {taskName}：綠框放在 {hitName} 上，高度 {best - c.y:0.00} m（{(bestVisible ? "看得到的桌面" : "沒有對應的模型表面")}）");
        surface.x = c.x; surface.z = c.z;

        // Size the frame round the item: a bit wider than the plate.
        float itemW = 0.26f * k;
        if (requiredItem != null)
        {
            var rs = requiredItem.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                itemW = Mathf.Max(b.size.x, b.size.z);
            }
        }
        half = Mathf.Max(itemW * 0.85f, 0.18f * k);

        frame = new GameObject("PlaceFrame").transform;
        frame.SetParent(transform, true);
        frame.position = surface + Vector3.up * 0.008f * k;
        frame.rotation = Quaternion.Euler(0f, Mathf.Round(yaw / 90f) * 90f, 0f);

        Material baseMat = null;
        if (marker != null && marker.TryGetComponent<Renderer>(out var mr)) baseMat = mr.sharedMaterial;
        if (baseMat != null) frameMat = new Material(baseMat);
        else
        {
            var sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh == null) sh = Shader.Find("Standard");
            frameMat = new Material(sh);
        }
        SetFrameColor(frameColor);

        float bar = 0.04f * k, h2 = 0.015f * k, len = half * 2f + bar;
        Bar(new Vector3(0f, 0f, half), new Vector3(len, h2, bar));
        Bar(new Vector3(0f, 0f, -half), new Vector3(len, h2, bar));
        Bar(new Vector3(half, 0f, 0f), new Vector3(bar, h2, len));
        Bar(new Vector3(-half, 0f, 0f), new Vector3(bar, h2, len));
        // A faint fill so the square reads as "put it here".
        Bar(Vector3.down * 0.001f * k, new Vector3(half * 2f, 0.002f * k, half * 2f)).GetComponent<Renderer>().sharedMaterial =
            FillMaterial();
        frame.gameObject.SetActive(false);
    }

    bool HasVisibleTop(Collider col, Vector3 p)
    {
        Transform root = col.transform.parent != null ? col.transform.parent : col.transform;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            Bounds b = r.bounds;
            if (p.x < b.min.x - 0.02f || p.x > b.max.x + 0.02f || p.z < b.min.z - 0.02f || p.z > b.max.z + 0.02f) continue;
            if (Mathf.Abs(b.max.y - p.y) <= 0.06f * k) return true;
        }
        return false;
    }

    GameObject Bar(Vector3 local, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "FrameBar";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(frame, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = frameMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    Material FillMaterial()
    {
        var m = new Material(frameMat);
        Color c = frameColor; c.a = 0.3f;
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        return m;
    }

    void SetFrameColor(Color c)
    {
        if (frameMat == null) return;
        if (frameMat.HasProperty("_TintColor")) frameMat.SetColor("_TintColor", c);
        if (frameMat.HasProperty("_Color")) frameMat.SetColor("_Color", c);
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (Done) return;
        if (gm != null && gm.FireStarted)
        {
            if (marker != null) marker.SetActive(false);
            if (frame != null) frame.gameObject.SetActive(false);
            enabled = false;
            return;
        }
        if (requiredItem == null) return;

        // Find the table top the first time the item is carried (everything in the room is in place by then).
        if (!frameTried && requiredItem.IsHeld) { frameTried = true; BuildFrame(); }

        // Show the frame (pulsing) while the player carries the item.
        if (frame != null)
        {
            bool show = requiredItem.IsHeld;
            if (frame.gameObject.activeSelf != show) frame.gameObject.SetActive(show);
            if (show)
            {
                Color c = frameColor;
                c.a = Mathf.Lerp(0.6f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * 5f));
                SetFrameColor(c);
            }
        }
        if (requiredItem.IsHeld) return;

        if (InFrame(requiredItem.transform.position))
        {
            Done = true;
            if (marker != null) marker.SetActive(false);
            if (frame != null) frame.gameObject.SetActive(false);
            if (gm != null) gm.OnShiftTaskDone();
        }
    }

    bool InFrame(Vector3 p)
    {
        if (frame == null)
        {
            Vector3 local = transform.InverseTransformPoint(p);
            return Mathf.Abs(local.x) <= size.x * 0.5f && local.y >= -0.5f && local.y <= size.y &&
                   Mathf.Abs(local.z) <= size.z * 0.5f;
        }
        Vector3 l = frame.InverseTransformPoint(p);
        float tol = half + 0.05f * k;
        float dy = p.y - surface.y;
        return Mathf.Abs(l.x) <= tol && Mathf.Abs(l.z) <= tol && dy >= -0.15f * k && dy <= 0.35f * k;
    }

    /// <summary>The zone whose table the player is standing at with this item (for the hint), or null.</summary>
    static float Reach => Mathf.Max(1f, GameManager.Instance != null ? GameManager.Instance.Settings.handReach : 1f);

    public static TaskDropZone NearZoneFor(HoldableItem item, InteractionController user)
    {
        if (item == null || user == null) return null;
        foreach (var z in all)
        {
            if (z == null || !z.enabled || z.Done || z.frame == null || z.requiredItem != item) continue;
            Vector3 d = z.surface - user.transform.position; d.y = 0f;
            if (d.magnitude <= z.snapRadius * Reach) return z;
        }
        return null;
    }

    /// <summary>
    /// The zone whose frame this item would go into if dropped now, or null: the crosshair is on the
    /// frame (on the table top), or the item in hand is right above it.
    /// </summary>
    public static TaskDropZone SnapZoneFor(HoldableItem item, InteractionController user)
    {
        var z = NearZoneFor(item, user);
        if (z == null) return null;
        // Easy mode (reach > 1): a bigger catch area around the frame.
        float tol = z.half + 0.08f * z.k + (Reach - 1f) * z.half * 0.8f;
        // Item held over the frame?
        Vector3 li = z.frame.InverseTransformPoint(item.transform.position);
        if (Mathf.Abs(li.x) <= tol && Mathf.Abs(li.z) <= tol && li.y > -0.05f * z.k) return z;
        // Crosshair on the frame?
        if (user.eye != null)
        {
            Transform e = user.eye.transform;
            var plane = new Plane(Vector3.up, z.surface);
            var ray = new Ray(e.position, e.forward);
            if (plane.Raycast(ray, out float t) && t <= user.Reach + 0.5f * z.k)
            {
                Vector3 lp = z.frame.InverseTransformPoint(ray.GetPoint(t));
                if (Mathf.Abs(lp.x) <= tol && Mathf.Abs(lp.z) <= tol) return z;
            }
        }
        return null;
    }

    /// <summary>
    /// Called when the player presses E or Q. If the item belongs to a zone whose frame is close by,
    /// set it down in the frame and return true; otherwise return false (a normal drop).
    /// </summary>
    public static bool TrySnap(HoldableItem item, InteractionController user)
    {
        var z = SnapZoneFor(item, user);
        if (z == null) return false;
        item.PlaceAt(z.surface, z.frame.eulerAngles.y);
        var snd = item.GetComponent<PorcelainSound>();
        if (snd != null) snd.PlayPlace();
        return true;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(new Vector3(0f, size.y * 0.5f, 0f), size);
    }
}
