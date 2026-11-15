using UnityEngine;

/// <summary>
/// Matches the control scheme from the team's slide:
/// E = pick up / interact, Q = drop held item, Left/Right click = use held item.
/// Put this on the Player alongside FirstPersonController.
/// </summary>
public class InteractionController : MonoBehaviour
{
    [Header("Refs")]
    public Camera eye;
    public Transform holdPoint;

    [Header("Settings")]
    public float interactRange = 2.5f;
    public LayerMask interactMask = ~0;

    public HoldableItem HeldItem { get; private set; }
    IInteractable focused;

    /// <summary>Current prompt text for UI (e.g. "Press E to pick up Fire Extinguisher"), or null.</summary>
    public string CurrentPrompt => focused?.InteractionPrompt;

    void Update()
    {
        UpdateFocus();

        if (Input.GetKeyDown(KeyCode.E)) TryInteract();
        if (Input.GetKeyDown(KeyCode.Q)) DropHeldItem();

        if (HeldItem != null)
        {
            if (Input.GetMouseButtonDown(0)) HeldItem.OnUseDown(this);
            if (Input.GetMouseButton(0)) HeldItem.OnUseHold(this);
            if (Input.GetMouseButtonUp(0)) HeldItem.OnUseUp(this);
            if (Input.GetMouseButtonDown(1)) HeldItem.OnAltUseDown(this);
        }
    }

    void UpdateFocus()
    {
        focused = null;
        if (eye == null) return;

        if (Physics.Raycast(eye.transform.position, eye.transform.forward, out RaycastHit hit,
                interactRange, interactMask, QueryTriggerInteraction.Collide))
        {
            var interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable != null && interactable.CanInteract(this))
                focused = interactable;
        }
    }

    void TryInteract()
    {
        if (focused == null) return;

        // Allow finding the cat even while already holding an item.
        if (HeldItem == null || focused is CatAI)
        {
            focused.Interact(this);
        }
    }

    public void PickUp(HoldableItem item)
    {
        if (HeldItem != null) DropHeldItem();
        HeldItem = item;
        item.OnPickedUp(holdPoint);
    }

    public void DropHeldItem()
    {
        if (HeldItem == null) return;
        HeldItem.OnDropped();
        HeldItem = null;
    }
}
