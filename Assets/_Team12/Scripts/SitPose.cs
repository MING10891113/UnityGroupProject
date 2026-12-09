using UnityEngine;

/// <summary>
/// Makes a standing humanoid NPC sit on the seat behind it (booth / chair), in code,
/// so the upper body can keep playing its eating / drinking animation.
///   - The NPC's root (feet) stands in front of the seat, facing the table.
///   - Each frame the hips are lowered onto the seat, thighs point forward, shins point down.
/// It finds the seat height itself by looking down behind the NPC, so the layout team can
/// move a customer to another seat. When the NPC starts evacuating it stands up.
/// Runs after the Animator and after PanicMotion.
/// </summary>
[DefaultExecutionOrder(100)]
public class SitPose : MonoBehaviour
{
    [Tooltip("Off = stand normally.")]
    public bool sitting = true;

    NPCEvacuate npc;
    Animator anim;
    Transform hips, lUpper, lLower, lFoot, rUpper, rLower, rFoot;
    float thigh, shin;
    float seatY;
    bool ready;

    void Start()
    {
        npc = GetComponent<NPCEvacuate>();
        anim = GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman) return;
        hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        lLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        if (hips == null || lUpper == null || lLower == null || lFoot == null) return;

        thigh = Vector3.Distance(lUpper.position, lLower.position);
        shin = Vector3.Distance(lLower.position, lFoot.position);
        float hipH = hips.position.y - transform.position.y; // standing hip height above the feet

        // Look for the seat surface under where the hips will be (one thigh-length behind the feet).
        Vector3 hipXZ = transform.position - transform.forward * thigh;
        float best = float.MinValue;
        foreach (var h in Physics.RaycastAll(hipXZ + Vector3.up * hipH * 1.5f, Vector3.down, hipH * 2f,
                                             ~0, QueryTriggerInteraction.Ignore))
        {
            float above = h.point.y - transform.position.y;
            if (h.normal.y < 0.7f || above < hipH * 0.25f || above > hipH * 0.9f) continue;
            if (h.point.y > best) best = h.point.y;
        }
        if (best == float.MinValue) { sitting = false; return; } // no seat found: keep standing
        seatY = best;
        ready = true;
    }

    void LateUpdate()
    {
        if (!ready || !sitting) return;
        if (npc != null && (npc.State == NPCEvacuate.NPCState.Evacuating || npc.State == NPCEvacuate.NPCState.Escaped))
        {
            sitting = false; // stand up and go
            return;
        }

        Transform root = transform;
        // Hips: down onto the seat and back over it.
        Vector3 hipPos = root.position - root.forward * thigh * 0.9f;
        hipPos.y = seatY + shin * 0.08f;
        hips.position = new Vector3(hipPos.x, hipPos.y, hipPos.z);

        // Thighs forward along the seat, shins down to the floor.
        Aim(lUpper, lLower, root.forward);
        Aim(rUpper, rLower, root.forward);
        Aim(lLower, lFoot, -root.up * 0.95f + root.forward * 0.2f);
        Aim(rLower, rFoot, -root.up * 0.95f + root.forward * 0.2f);
    }

    static void Aim(Transform bone, Transform child, Vector3 dir)
    {
        if (bone == null || child == null) return;
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-6f) return;
        bone.rotation = Quaternion.FromToRotation(cur, dir.normalized) * bone.rotation;
    }
}
