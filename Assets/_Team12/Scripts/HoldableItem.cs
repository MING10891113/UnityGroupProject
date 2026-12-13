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

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();

        // Very thin items (plates) can slip through the floor when dropped: keep the box at least 6 cm thick.
        if (col is BoxCollider box)
        {
            float sy = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
            if (box.size.y * sy < 0.06f) box.size = new Vector3(box.size.x, 0.06f / sy, box.size.z);
        }
    }

    public string InteractionPrompt => $"按 E 拾取 {itemName}";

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
    }

    public void OnDropped()
    {
        IsHeld = false;
        transform.SetParent(null, true);
        // Level it so a plate lands flat.
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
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

    // Override whichever of these make sense for the item.
    public virtual void OnUseDown(InteractionController user) { }
    public virtual void OnUseHold(InteractionController user) { }
    public virtual void OnUseUp(InteractionController user) { }
    public virtual void OnAltUseDown(InteractionController user) { }
}
