using UnityEngine;

/// <summary>
/// Base class for anything pickable (E), droppable (Q), and usable (L/R click).
/// Subclass this for specific items, e.g. FireExtinguisher below.
/// </summary>
[RequireComponent(typeof(Collider))]
public class HoldableItem : MonoBehaviour, IInteractable
{
    public string itemName = "Item";

    Rigidbody rb;
    Collider col;
    RigidbodyInterpolation savedInterpolation;
    BoxCollider plate;
    readonly RaycastHit[] carryHits = new RaycastHit[16];
    public bool IsPlate => plate != null;
    public float RimRadius => plate.size.x * Mathf.Abs(worldScale.x) * 0.5f;
    public Vector3 RimCenter => transform.TransformPoint(plate.center);
    Vector3 worldScale;   // the item's size in the world, kept the same however it is parented

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        worldScale = transform.lossyScale;

        // Very thin items (plates) can slip through the floor when dropped: keep the box at least 6 cm thick.
        if (col is BoxCollider box)
        {
            if (transform.Find("PlateLook/Plate") != null) plate = box;
            float sy = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
            if (box.size.y * sy < 0.06f) box.size = new Vector3(box.size.x, 0.06f / sy, box.size.z);
        }
    }

    public string InteractionPrompt => Loc.T($"按 E 拾取 {itemName}", $"Press E to pick up the {Loc.Name(itemName)}");

    /// <summary>True while it is in the player's hand.</summary>
    public bool IsHeld { get; private set; }

    public bool CanInteract(InteractionController interactor) =>
        interactor.HeldItem == null && interactor.CarriedCat == null;

    public void Interact(InteractionController interactor) => interactor.PickUp(this);

    public void OnPickedUp(Transform holdPoint)
    {
        IsHeld = true;
        if (rb != null)
        {
            // An interpolated Rigidbody keeps drawing itself at its own physics pose, so as a
            // child of the camera it would lag further and further behind. Switch it off while held.
            savedInterpolation = rb.interpolation;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        if (col != null) col.enabled = false;
        transform.SetParent(holdPoint, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        // Keep its real size in the hand (the player/camera may be scaled).
        KeepWorldScale();
    }

    // The camera has non-uniform scale. Work in world units and sweep the whole
    // plate (including the food and fingers), not just a ray through its centre.
    public void PositionPlate(Camera camera)
    {
        Transform eye = camera.transform;
        Vector3 offset = eye.forward * 1.02f - eye.up * 0.31f;
        float reach = offset.magnitude;
        Vector3 direction = offset / reach;
        Vector3 half = new Vector3(RimRadius + 0.07f, 0.095f, RimRadius + 0.01f);
        int count = Physics.BoxCastNonAlloc(eye.position, half, direction, carryHits,
                                            eye.rotation, reach, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = carryHits[i];
            if (hit.collider.transform.IsChildOf(eye.root)) continue;
            reach = Mathf.Min(reach, hit.distance - 0.02f);
        }
        // Keep the near edge in front of the near plane when backing into a corner.
        float min = (camera.nearClipPlane + half.z + 0.015f) / Vector3.Dot(direction, eye.forward);
        transform.position += eye.position + direction * Mathf.Max(min, reach) - RimCenter;
    }

    public void OnDropped()
    {
        IsHeld = false;
        transform.SetParent(null, true);
        // Level it so a plate lands flat.
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        // Back to its own size: SetParent keeps the scaled-up size from the hand, which used to
        // make the plate grow a little every time it was picked up and put down.
        KeepWorldScale();
        if (col != null) col.enabled = true;
        if (rb != null)
        {
            rb.position = transform.position; // start the physics exactly where it is drawn
            rb.rotation = transform.rotation;
            rb.isKinematic = false;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.interpolation = savedInterpolation;
        }
    }

    /// <summary>
    /// Sets the item down upright with its bottom on <paramref name="surface"/> (e.g. a plate in a
    /// table's place frame), at rest, so it doesn't land on the edge and slide off.
    /// </summary>
    public void PlaceAt(Vector3 surface, float yaw)
    {
        IsHeld = false;
        transform.SetParent(null, true);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        KeepWorldScale();
        transform.position = surface;
        if (col != null)
        {
            col.enabled = true;
            Physics.SyncTransforms();
            float bottom = col.bounds.min.y;
            transform.position += Vector3.up * (surface.y - bottom + 0.002f);
        }
        if (rb != null)
        {
            rb.position = transform.position;
            rb.rotation = transform.rotation;
            rb.isKinematic = false;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.interpolation = savedInterpolation;
        }
    }

    void KeepWorldScale()
    {
        Vector3 ps = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(
            worldScale.x / Mathf.Max(0.0001f, Mathf.Abs(ps.x)),
            worldScale.y / Mathf.Max(0.0001f, Mathf.Abs(ps.y)),
            worldScale.z / Mathf.Max(0.0001f, Mathf.Abs(ps.z)));
    }

    // Override whichever of these make sense for the item.
    public virtual void OnUseDown(InteractionController user) { }
    public virtual void OnUseHold(InteractionController user) { }
    public virtual void OnUseUp(InteractionController user) { }
    public virtual void OnAltUseDown(InteractionController user) { }
}
