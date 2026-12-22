using UnityEngine;

/// <summary>
/// The player's two forearms and hands holding whatever is in their hand (plate, extinguisher...),
/// at real-life size (the scene's scale is read from the player's eye height):
///   - palms under the left and right edges of the item, fingers tucked underneath, thumbs on top -
///     the way a waiter carries a plate
///   - the forearm goes back down out of the bottom of the view; a dark sleeve with a white cuff covers it
///     up to the wrist (fire-suit coloured when the suit is on).
/// Also holds a carried cat (CatAI then hides its own simple arms). InteractionController adds this.
/// </summary>
[DefaultExecutionOrder(100)]   // after CatAI has placed a carried cat this frame
public class HeldItemArms : MonoBehaviour
{
    public Color skinColor = new Color(0.88f, 0.69f, 0.56f);
    public Color sleeveColor = new Color(0.16f, 0.2f, 0.27f);
    public Color suitSleeveColor = new Color(0.78f, 0.74f, 0.62f);
    public Color cuffColor = new Color(0.93f, 0.93f, 0.9f);

    InteractionController interaction;
    GameObject root;
    Material skin, cloth;

    class Arm
    {
        public Transform forearm, sleeve, cuff;   // capsules / cylinder from elbow towards the wrist
        public Transform hand;                     // palm and fingers are its children
        public Transform thumbBase;
        public Transform thumb;                    // child of hand, raised to lie on top of the item
    }
    readonly Arm[] arms = new Arm[2];

    void Awake() => interaction = GetComponent<InteractionController>();

    void OnDestroy() { if (root != null) Destroy(root); }

    /// <summary>Scene scale: the player's eye height over 1.6 m (the scene is built bigger than life).</summary>
    float SceneScale(Transform eye)
    {
        var gm = GameManager.Instance;
        if (gm != null && gm.player != null && gm.player.TryGetComponent<Collider>(out var c))
            return Mathf.Clamp((eye.position.y - c.bounds.min.y) / 1.6f, 0.6f, 3f);
        return 1f;
    }

    void LateUpdate()
    {
        var item = interaction != null ? interaction.HeldItem : null;
        var cat = interaction != null ? interaction.CarriedCat : null;
        bool show = interaction != null && interaction.eye != null && !GameMenu.IsPaused
                    && (cat != null || (item != null && item.IsHeld));
        if (!show) { if (root != null && root.activeSelf) root.SetActive(false); return; }
        Component held = cat != null ? (Component)cat : item;

        bool plate = item != null && item.IsPlate;
        if (plate) item.PositionPlate(interaction.eye);
        Bounds b = default;
        if (!plate)
        {
            bool any = false;
            foreach (var r in held.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) { if (root != null) root.SetActive(false); return; }
        }

        if (root == null) Build();
        if (!root.activeSelf) root.SetActive(true);
        cloth.color = PlayerBackpack.SuitOn ? suitSleeveColor : sleeveColor;

        Transform eye = interaction.eye.transform;
        float k = SceneScale(eye);
        Vector3 right = eye.right, fwd = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = eye.up;
        // Half width of the item across the view, and where its underside is.
        float halfW = Mathf.Abs(right.x) * b.extents.x + Mathf.Abs(right.y) * b.extents.y + Mathf.Abs(right.z) * b.extents.z;
        float bottom = b.min.y;
        bool flat = b.size.y < Mathf.Max(b.size.x, b.size.z) * 0.5f;   // plate-like: hold from below; else grip the sides

        // A world-axis bounding box changes width with yaw, and becomes "tall"
        // whenever the player looks down. Grip the actual rim in the plate's frame.
        Vector3 up = Vector3.up;
        if (plate)
        {
            flat = true;
            fwd = item.transform.forward;
            up = item.transform.up;
            halfW = item.RimRadius;
            k = halfW / 0.19f;
        }

        for (int side = 0; side < 2; side++)
        {
            float sx = side == 0 ? -1f : 1f;
            var arm = arms[side];
            Vector3 inward = -right * sx;
            // Palm at the edge, a little in from it; for tall things (extinguisher) the hands hold the sides lower down.
            // A cat is held further in: one hand under its rear, the other under its chest.
            float edge = cat != null ? halfW * 0.55f : halfW - 0.02f * k;
            Vector3 palm = b.center + right * sx * edge - fwd * 0.01f * k;
            palm.y = flat ? bottom - 0.014f * k : Mathf.Lerp(b.min.y, b.center.y, 0.45f);
            if (plate)
                palm = item.RimCenter + right * sx * (halfW + 0.015f * k) - up * (0.038f * k);
            else if (!flat) palm += right * sx * 0.03f * k;

            // Hand: local +x points inward (fingers), +y up (thumb side is on top for a plate), +z forward.
            Vector3 handUp = flat ? up : -inward;
            Vector3 handFwd = flat ? Vector3.Cross(inward, handUp).normalized : fwd;
            if (Vector3.Dot(handFwd, fwd) < 0f) handFwd = -handFwd;
            var rot = Quaternion.LookRotation(handFwd, handUp);
            arm.hand.SetPositionAndRotation(palm, rot);
            // Fingers (local +x) must point in towards the item: mirror the hand that comes out the wrong way.
            arm.hand.localScale = new Vector3(Vector3.Dot(rot * Vector3.right, inward) >= 0f ? k : -k, k, k);
            // Thumb resting on the rim: as high as the item's edge (a plate's rim, not the food on it).
            float rimTop = flat ? bottom + Mathf.Min(b.size.y, 0.05f * k) : palm.y;
            float lift = flat ? Mathf.Clamp((rimTop - palm.y) / k - 0.03f, 0f, 0.08f) : 0f;
            arm.thumb.localPosition = plate ? new Vector3(-0.014f, 0.029f, 0f) : new Vector3(0f, lift, 0f);
            arm.thumbBase.gameObject.SetActive(plate);

            // Wrist at the back of the palm (so arm and hand join); the elbow comes in from the lower corner
            // of the view, so the forearm reads as coming from the player's body.
            Vector3 wrist = arm.hand.TransformPoint(new Vector3(-0.055f, -0.004f, 0f));
            float near = interaction.eye.nearClipPlane;
            Vector3 elbow = eye.position + eye.forward * Mathf.Max(near + 0.06f * k, 0.16f * k)
                            - eye.up * 0.3f * k + eye.right * sx * 0.24f * k;
            // The capsule mesh is two units tall; its end caps must overlap the palm.
            Segment(arm.forearm, elbow, wrist + (wrist - elbow).normalized * 0.018f * k, 0.03f * k);
            Vector3 cuffAt = Vector3.Lerp(elbow, wrist, 0.8f);
            Segment(arm.sleeve, elbow - (wrist - elbow) * 0.5f, cuffAt, 0.043f * k);
            Vector3 dir = (wrist - elbow).normalized;
            arm.cuff.position = cuffAt;
            arm.cuff.rotation = Quaternion.FromToRotation(Vector3.up, dir);
            arm.cuff.localScale = new Vector3(0.096f * k, 0.012f * k, 0.096f * k);
        }
    }

    static void Segment(Transform t, Vector3 a, Vector3 b, float radius)
    {
        Vector3 d = b - a;
        t.position = (a + b) * 0.5f;
        t.rotation = Quaternion.FromToRotation(Vector3.up, d);
        t.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f);
    }

    GameObject Part(PrimitiveType type, string name, Transform parent, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    /// <summary>A capsule finger from `from` to `to` (hand-local metres at scale 1).</summary>
    void Finger(Transform hand, string name, Vector3 from, Vector3 to, float radius)
    {
        var f = Part(PrimitiveType.Capsule, name, hand, skin).transform;
        Vector3 d = to - from;
        f.localPosition = (from + to) * 0.5f;
        f.localRotation = Quaternion.FromToRotation(Vector3.up, d);
        f.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f + radius, radius * 2f);
    }

    void Build()
    {
        root = new GameObject("HeldItemArms");
        var shader = Shader.Find("Standard");
        skin = new Material(shader) { color = skinColor };
        skin.SetFloat("_Glossiness", 0.32f);
        cloth = new Material(shader) { color = sleeveColor };
        cloth.SetFloat("_Glossiness", 0.12f);
        var cuffMat = new Material(shader) { color = cuffColor };
        cuffMat.SetFloat("_Glossiness", 0.15f);
        for (int i = 0; i < 2; i++)
        {
            var a = new Arm();
            a.forearm = Part(PrimitiveType.Capsule, "Forearm", root.transform, skin).transform;
            a.sleeve = Part(PrimitiveType.Capsule, "Sleeve", root.transform, cloth).transform;
            a.cuff = Part(PrimitiveType.Cylinder, "Cuff", root.transform, cuffMat).transform;
            a.hand = new GameObject("Hand").transform;
            a.hand.SetParent(root.transform, false);
            // Palm: a flattened rounded block, fingers point along +x (in under the plate), +y is up.
            var palm = Part(PrimitiveType.Sphere, "Palm", a.hand, skin).transform;
            palm.localPosition = new Vector3(0.01f, 0f, 0f);
            palm.localScale = new Vector3(0.1f, 0.026f, 0.08f);
            // Four fingers under the item, slightly fanned and curled up at the tips.
            for (int f = 0; f < 4; f++)
            {
                float z = -0.03f + f * 0.02f;
                float len = f == 0 || f == 3 ? 0.06f : 0.07f;
                Vector3 baseP = new Vector3(0.05f, 0.002f, z);
                Vector3 mid = baseP + new Vector3(len * 0.6f, 0.004f, z * 0.08f);
                Vector3 tip = mid + new Vector3(len * 0.35f, 0.012f, 0f);
                Finger(a.hand, "Finger", baseP, mid, 0.0072f);
                Finger(a.hand, "FingerTip", mid, tip, 0.0064f);
            }
            // Thumb comes up round the edge and lies on top of the item.
            Vector3 t0 = new Vector3(0.005f, 0.012f, 0.045f), t1 = new Vector3(0.025f, 0.03f, 0.04f), t2 = new Vector3(0.06f, 0.034f, 0.028f);
            a.thumbBase = Part(PrimitiveType.Capsule, "ThumbBase", a.hand, skin).transform;
            a.thumbBase.localPosition = new Vector3(-0.012f, 0.02f, 0.037f);
            a.thumbBase.localRotation = Quaternion.Euler(22f, 0f, 0f);
            a.thumbBase.localScale = new Vector3(0.024f, 0.029f, 0.024f);
            a.thumb = new GameObject("ThumbRoot").transform;
            a.thumb.SetParent(a.hand, false);
            Finger(a.thumb, "Thumb", t0, t1, 0.0088f);
            Finger(a.thumb, "ThumbTip", t1, t2, 0.0078f);
            arms[i] = a;
        }
    }
}
