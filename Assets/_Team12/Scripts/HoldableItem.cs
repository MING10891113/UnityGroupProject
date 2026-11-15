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

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
    }

    public string InteractionPrompt => $"按 E 拾取 {itemName}";

    public bool CanInteract(InteractionController interactor) => interactor.HeldItem == null;

    public void Interact(InteractionController interactor) => interactor.PickUp(this);

    public void OnPickedUp(Transform holdPoint)
    {
        transform.SetParent(holdPoint, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        if (rb != null) rb.isKinematic = true;
        if (col != null) col.enabled = false;
    }

    public void OnDropped()
    {
        transform.SetParent(null);
        if (rb != null) rb.isKinematic = false;
        if (col != null) col.enabled = true;
    }

    // Override whichever of these make sense for the item.
    public virtual void OnUseDown(InteractionController user) { }
    public virtual void OnUseHold(InteractionController user) { }
    public virtual void OnUseUp(InteractionController user) { }
    public virtual void OnAltUseDown(InteractionController user) { }
}
