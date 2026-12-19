using UnityEngine;

/// <summary>
/// Two forearms coming up from the bottom of the view and holding whatever item is in the
/// player's hand (plate, extinguisher...). Same look as the arms that carry a cat (CatAI);
/// sleeves turn fire-suit coloured when the suit is on. InteractionController adds this.
/// </summary>
public class HeldItemArms : MonoBehaviour
{
    public Color skinColor = new Color(0.93f, 0.76f, 0.63f);
    public Color sleeveColor = new Color(0.2f, 0.25f, 0.32f);
    public Color suitSleeveColor = new Color(0.78f, 0.74f, 0.62f);

    InteractionController interaction;
    GameObject arms;
    Transform[] parts;
    Material clothMat;

    void Awake() => interaction = GetComponent<InteractionController>();

    void OnDestroy() { if (arms != null) Destroy(arms); }

    void LateUpdate()
    {
        var item = interaction != null ? interaction.HeldItem : null;
        bool show = item != null && interaction.CarriedCat == null && item.IsHeld && interaction.eye != null && !GameMenu.IsPaused;
        if (!show) { if (arms != null && arms.activeSelf) arms.SetActive(false); return; }

        var rs = item.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { if (arms != null) arms.SetActive(false); return; }
        Bounds b = rs[0].bounds;
        foreach (var r in rs) if (r.enabled) b.Encapsulate(r.bounds);

        if (arms == null) Build();
        if (!arms.activeSelf) arms.SetActive(true);
        clothMat.color = PlayerBackpack.SuitOn ? suitSleeveColor : sleeveColor;

        Transform eye = interaction.eye.transform;
        float near = interaction.eye.nearClipPlane;
        Vector3 c = b.center;
        float L = Mathf.Max(0.2f, Vector3.Distance(eye.position, c));   // the scene's own scale: how far the item is held
        // Half width of the item seen from the camera, and how far below its middle to hold it.
        float halfW = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(eye.right.x), Mathf.Abs(eye.right.y), Mathf.Abs(eye.right.z))));
        float halfH = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(eye.up.x), Mathf.Abs(eye.up.y), Mathf.Abs(eye.up.z))));
        halfW = Mathf.Clamp(halfW, L * 0.08f, L * 0.45f);
        for (int side = 0; side < 2; side++)
        {
            float sx = side == 0 ? -1f : 1f;
            // Hands under the left and right edges of the item, a little towards the middle.
            Vector3 hand = c + eye.right * (sx * halfW * 0.8f) - eye.up * (halfH * 0.6f + L * 0.02f) - eye.forward * (L * 0.03f);
            Vector3 elbow = eye.position + eye.forward * Mathf.Max(near + 0.05f, L * 0.35f) - eye.up * (L * 0.7f)
                            + eye.right * (Vector3.Dot(hand - eye.position, eye.right) + sx * L * 0.12f);
            Vector3 wrist = Vector3.Lerp(elbow, hand, 0.55f);
            Segment(parts[side * 3 + 0], elbow, wrist, L * 0.075f);   // sleeve
            Segment(parts[side * 3 + 1], wrist, hand, L * 0.055f);    // forearm
            parts[side * 3 + 2].position = hand + (hand - wrist).normalized * (L * 0.03f);   // hand, palm up
            parts[side * 3 + 2].rotation = Quaternion.LookRotation(hand - wrist, eye.up);
            parts[side * 3 + 2].localScale = new Vector3(L * 0.13f, L * 0.06f, L * 0.17f);
        }
    }

    static void Segment(Transform t, Vector3 a, Vector3 b, float radius)
    {
        Vector3 d = b - a;
        t.position = (a + b) * 0.5f;
        t.rotation = Quaternion.FromToRotation(Vector3.up, d);
        t.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f);
    }

    void Build()
    {
        arms = new GameObject("HeldItemArms");
        var shader = Shader.Find("Standard");
        var skin = new Material(shader) { color = skinColor };
        clothMat = new Material(shader) { color = sleeveColor };
        parts = new Transform[6];
        for (int i = 0; i < 6; i++)
        {
            var part = GameObject.CreatePrimitive(i % 3 == 2 ? PrimitiveType.Sphere : PrimitiveType.Capsule);
            Destroy(part.GetComponent<Collider>());
            part.name = i % 3 == 0 ? "Sleeve" : i % 3 == 1 ? "Forearm" : "Hand";
            part.transform.SetParent(arms.transform, false);
            var r = part.GetComponent<Renderer>();
            r.sharedMaterial = i % 3 == 0 ? clothMat : skin;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            parts[i] = part.transform;
        }
    }
}
