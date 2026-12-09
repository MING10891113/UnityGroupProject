using UnityEngine;

/// <summary>
/// Hold C to crouch: the camera drops, the collider gets shorter and you move at half speed.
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
    [Range(0.3f, 1f)] public float colliderHeightMultiplier = 0.6f;
    public float transitionSpeed = 8f;

    public bool IsCrouching { get; private set; }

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
        bool want = Input.GetKey(key);
        if (want != IsCrouching)
        {
            IsCrouching = want;
            if (movement != null) movement.moveSpeed = baseSpeed * (want ? speedMultiplier : 1f);
        }

        float target = IsCrouching ? 1f : 0f;
        if (Mathf.Approximately(blend, target)) return;
        blend = Mathf.MoveTowards(blend, target, Time.deltaTime * transitionSpeed);

        if (cameraTransform != null)
            cameraTransform.localPosition = camStandLocal + Vector3.down * (cameraDrop * blend);

        // Shorten the collider while keeping the feet where they are.
        float h = Mathf.Lerp(standHeight, standHeight * colliderHeightMultiplier, blend);
        Vector3 c = standCenter + Vector3.down * ((standHeight - h) * 0.5f);
        if (capsule != null) { capsule.height = h; capsule.center = c; }
        else if (box != null) { var s = box.size; s.y = h; box.size = s; box.center = c; }
    }

    void OnDisable()
    {
        if (movement != null && baseSpeed > 0f) movement.moveSpeed = baseSpeed;
    }
}
