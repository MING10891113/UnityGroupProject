using UnityEngine;

/// <summary>
/// Press C to crouch, press C again to stand up (toggle): the camera drops, the collider gets
/// shorter and you move at half speed. You stay crouched if there is no room to stand (under a table).
/// Keeps your head under the smoke layer. Works next to the team's PlayerMovement
/// without changing it (it only adjusts PlayerMovement.moveSpeed while crouched).
/// For VR later: drive IsCrouching from the headset height instead of the key.
/// </summary>
public class PlayerCrouch : MonoBehaviour
{
    public KeyCode key = KeyCode.C;
    public Transform cameraTransform;
    [Tooltip("How far the camera drops when crouching (metres).")]
    public float cameraDrop = 0.7f;
    [Range(0.2f, 1f)] public float speedMultiplier = 0.5f;
    [Tooltip("Never shorter than this fraction of the standing collider (the camera drop decides the height otherwise).")]
    [Range(0.3f, 1f)] public float colliderHeightMultiplier = 0.6f;
    public float transitionSpeed = 8f;

    public bool IsCrouching { get; private set; }

    /// <summary>Crouch or stand up from code (e.g. a future VR headset-height check).</summary>
    public void SetCrouching(bool crouch)
    {
        if (crouch == IsCrouching) return;
        if (!crouch && !HasHeadroom()) return; // something above the head: stay down
        IsCrouching = crouch;
        if (movement != null) movement.moveSpeed = baseSpeed * (crouch ? speedMultiplier : 1f);
    }

    PlayerMovement movement;
    float baseSpeed;
    Vector3 camStandLocal;
    CapsuleCollider capsule;
    BoxCollider box;
    float standHeight;
    Vector3 standCenter;
    float blend; // 0 stand .. 1 crouch

    void Start()
    {
        movement = GetComponent<PlayerMovement>();
        if (movement != null) baseSpeed = movement.moveSpeed;
        if (cameraTransform == null)
        {
            var cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraTransform = cam.transform;
        }
        if (cameraTransform != null) camStandLocal = cameraTransform.localPosition;

        capsule = GetComponent<CapsuleCollider>();
        box = capsule == null ? GetComponent<BoxCollider>() : null;
        if (capsule != null) { standHeight = capsule.height; standCenter = capsule.center; }
        else if (box != null) { standHeight = box.size.y; standCenter = box.center; }
    }

    void Update()
    {
        if (GameMenu.IsPaused) return;   // Esc pause menu is open
        if (Input.GetKeyDown(key)) SetCrouching(!IsCrouching);
        // Starting to sprint stands you up (when there's room), so you don't have to press C first.
        else if (IsCrouching && Input.GetKeyDown(KeyCode.LeftShift)) SetCrouching(false);

        float target = IsCrouching ? 1f : 0f;
        if (Mathf.Approximately(blend, target)) return;
        blend = Mathf.MoveTowards(blend, target, Time.deltaTime * transitionSpeed);

        if (cameraTransform != null)
            cameraTransform.localPosition = camStandLocal + Vector3.down * (cameraDrop * blend);

        // Shorten the collider while keeping the feet where they are; the top follows the camera down.
        float h = Mathf.Lerp(standHeight, CrouchHeight(), blend);
        Vector3 c = standCenter + Vector3.down * ((standHeight - h) * 0.5f);
        if (capsule != null) { capsule.height = h; capsule.center = c; }
        else if (box != null) { var s = box.size; s.y = h; box.size = s; box.center = c; }
    }

    float CrouchHeight()
    {
        float scaleY = Mathf.Max(Mathf.Abs(transform.lossyScale.y), 0.0001f);
        float byCamera = standHeight - (cameraTransform != null ? cameraDrop / scaleY : 0f);
        float min = capsule != null ? capsule.radius * 2f + 0.05f : 0.2f;
        return Mathf.Max(byCamera, standHeight * colliderHeightMultiplier, min);
    }

    /// <summary>Room above the crouched collider to stand up again?</summary>
    bool HasHeadroom()
    {
        if (capsule == null && box == null) return true;
        float scaleY = Mathf.Abs(transform.lossyScale.y);
        float r = capsule != null ? capsule.radius * Mathf.Abs(transform.lossyScale.x) : Mathf.Min(box.size.x, box.size.z) * 0.5f * Mathf.Abs(transform.lossyScale.x);
        r *= 0.9f;
        Vector3 feet = transform.TransformPoint(standCenter - Vector3.up * standHeight * 0.5f);
        Vector3 bottom = feet + Vector3.up * (CrouchHeight() * scaleY - r);      // top of the crouched body
        Vector3 top = feet + Vector3.up * (standHeight * scaleY - r);
        if (top.y <= bottom.y) return true;
        foreach (var c in Physics.OverlapCapsule(bottom, top, r, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(transform) && c.attachedRigidbody == null) return false;
        return true;
    }

    void OnDisable()
    {
        if (movement != null && baseSpeed > 0f) movement.moveSpeed = baseSpeed;
    }
}
