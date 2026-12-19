using UnityEngine;

/// <summary>
/// Matches the control scheme from the team's slide:
/// E = pick up / interact, and with a plate in hand E puts it into the table's green frame
/// (crosshair on the frame); Q = drop held item (or put the cat down),
/// Left/Right click = use held item.
/// A cat needs both hands: picking one up drops whatever you were holding,
/// and you carry one cat at a time.
/// </summary>
public class InteractionController : MonoBehaviour
{
    [Header("Refs")]
    public Camera eye;
    public Transform holdPoint;

    [Header("Settings")]
    public float interactRange = 2.5f;
    public LayerMask interactMask = ~0;

    /// <summary>Interact distance after the difficulty's reach (easy mode reaches further).</summary>
    public float Reach => interactRange * Mathf.Max(1f, GameManager.Instance != null ? GameManager.Instance.Settings.handReach : 1f);

    public HoldableItem HeldItem { get; private set; }
    public CatAI CarriedCat { get; private set; }
    IInteractable focused;

    /// <summary>Current prompt text for UI (e.g. "按 E 拾取 滅火器"), or null.</summary>
    public string CurrentPrompt => focused?.InteractionPrompt;

    void Start()
    {
        // Arms holding the item in your hand (the cat has its own carrying arms).
        if (GetComponent<HeldItemArms>() == null) gameObject.AddComponent<HeldItemArms>();
    }

    void Update()
    {
        if (GameMenu.IsPaused) return;   // Esc pause menu is open
        UpdateFocus();

        if (Input.GetKeyDown(KeyCode.E))
        {
            // Holding a plate and aiming at its green frame: E sets it down there.
            if (HeldItem != null && TaskDropZone.SnapZoneFor(HeldItem, this) != null) PlaceHeldItem();
            else TryInteract();
        }
        if (Input.GetKeyDown(KeyCode.Q))
        {
            if (CarriedCat != null) PutDownCat();
            else DropHeldItem();
        }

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

        // Nearest hit that isn't the player's own body (the camera sits above its collider).
        // Plates are easier to grab in easy mode; everything else keeps the normal range.
        var hits = Physics.RaycastAll(eye.transform.position, eye.transform.forward,
                                      Reach, interactMask, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        Collider nearest = null;
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance > interactRange && h.collider.GetComponentInParent<HoldableItem>() == null) continue;
            if (h.distance < best) { best = h.distance; nearest = h.collider; }
        }
        if (nearest != null)
        {
            var interactable = nearest.GetComponentInParent<IInteractable>();
            if (interactable != null && interactable.CanInteract(this))
                focused = interactable;
        }
    }

    void TryInteract()
    {
        if (focused == null) return;
        // Each IInteractable decides in CanInteract whether it needs free hands.
        focused.Interact(this);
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
        HeldItem.OnUseUp(this); // e.g. stop the extinguisher spray
        // Near a task's table frame: set the plate down neatly in it; otherwise just let go.
        if (!TaskDropZone.TrySnap(HeldItem, this)) HeldItem.OnDropped();
        HeldItem = null;
    }

    /// <summary>Put the held plate into the green frame it is aimed at (E). Returns false if not aimed at one.</summary>
    public bool PlaceHeldItem()
    {
        if (HeldItem == null || TaskDropZone.SnapZoneFor(HeldItem, this) == null) return false;
        HeldItem.OnUseUp(this);
        if (!TaskDropZone.TrySnap(HeldItem, this)) return false;
        HeldItem = null;
        return true;
    }

    /// <summary>Called by CatAI when the player picks it up.</summary>
    public void BeginCarry(CatAI cat)
    {
        DropHeldItem(); // a scared cat needs both hands
        CarriedCat = cat;
    }

    /// <summary>Called by GameManager when the cat is delivered to the exit.</summary>
    public void ReleaseCarriedCat() => CarriedCat = null;

    void PutDownCat()
    {
        var cat = CarriedCat;
        CarriedCat = null;

        Vector3 fwd = transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        Vector3 spot = transform.position + fwd.normalized * 0.8f;
        // Find the floor under that spot.
        if (Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f,
                ~0, QueryTriggerInteraction.Ignore))
            spot = hit.point;
        cat.PutDown(spot);
    }
}
