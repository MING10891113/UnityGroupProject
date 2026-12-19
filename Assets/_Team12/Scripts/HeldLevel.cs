using UnityEngine;

/// <summary>
/// On a held pan (child of the hand bone): every frame, after the animation,
///   1. straightens the wrist most of the way (the cooking clip bends it so far it looks broken
///      on this character), then
///   2. turns the pan level with the floor around the fist, handle still pointing away from the hand.
/// Tools > Team12 > Apply NPC Skins adds it and fills in the bones.
/// </summary>
[DefaultExecutionOrder(110)]
public class HeldLevel : MonoBehaviour
{
    public Transform forearm, hand, middleFinger;
    [Range(0f, 1f)] public float straightenWrist = 0.85f;

    void LateUpdate()
    {
        if (forearm != null && hand != null && middleFinger != null && straightenWrist > 0f)
        {
            Vector3 arm = hand.position - forearm.position;
            Vector3 palm = middleFinger.position - hand.position;
            if (arm.sqrMagnitude > 1e-8f && palm.sqrMagnitude > 1e-8f)
            {
                Quaternion fix = Quaternion.FromToRotation(palm, arm);
                hand.rotation = Quaternion.Slerp(Quaternion.identity, fix, straightenWrist) * hand.rotation;
            }
        }
        Vector3 fwd = transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(transform.up, Vector3.up);
        if (fwd.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
    }
}
