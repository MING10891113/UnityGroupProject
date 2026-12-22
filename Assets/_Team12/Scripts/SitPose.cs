using UnityEngine;

/// <summary>
/// Makes a standing humanoid NPC sit on the seat behind it (booth / chair), in code,
/// so the upper body can keep playing its eating / drinking animation.
///   - The NPC's root (feet) stands in front of the seat, facing the table.
///   - Each frame the hips are lowered onto the seat, thighs point forward, the shins reach down so
///     the feet rest flat on the floor.
/// It finds the seat (height, front edge, backrest) itself by looking down behind the NPC, so the layout team can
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
    Transform hips, lUpper, lLower, lFoot, lToes, rUpper, rLower, rFoot, rToes;
    float thigh, shin, ankleH, hipsAboveJoints;
    float seatY, hipBack;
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
        lToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
        rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        rToes = anim.GetBoneTransform(HumanBodyBones.RightToes);
        if (hips == null || lUpper == null || lLower == null || lFoot == null) return;

        thigh = Vector3.Distance(lUpper.position, lLower.position);
        shin = Vector3.Distance(lLower.position, lFoot.position);
        float hipH = hips.position.y - transform.position.y; // standing hip height above the feet
        ankleH = Mathf.Clamp(lFoot.position.y - transform.position.y, 0f, shin * 0.25f);
        // The hips bone sits above the hip joints; the joints sit a thigh's thickness above the cushion.
        float joints = rUpper != null ? (lUpper.position.y + rUpper.position.y) * 0.5f : lUpper.position.y;
        hipsAboveJoints = Mathf.Clamp(hips.position.y - joints, 0f, thigh * 0.4f);

        // Walk backwards from the feet looking down for the seat: where it starts (front edge) and
        // where it ends (the backrest). Booths stand at different distances from their tables.
        float step = thigh * 0.04f, front = -1f, back = -1f, best = float.MinValue;
        for (float d = thigh * 0.1f; d <= thigh * 2.2f; d += step)
        {
            Vector3 from = transform.position - transform.forward * d + Vector3.up * hipH * 1.5f;
            float top = float.MinValue;
            bool blocked = false;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, hipH * 2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                float above = h.point.y - transform.position.y;
                if (above > hipH * 0.9f) { blocked = true; continue; }   // backrest / wall
                if (h.normal.y < 0.7f || above < hipH * 0.25f) continue;
                top = Mathf.Max(top, h.point.y);
            }
            if (top > float.MinValue && !blocked)
            {
                // The sloping join and the flat top of the backrest can both pass
                // the hip-height test on tall avatars. Stop at the edge of the cushion.
                if (front >= 0f && top > best + thigh * 0.08f) break;
                if (front < 0f) front = d;
                back = d;
                best = Mathf.Max(best, top);
            }
            else if (front >= 0f) break;   // past the seat
        }
        if (front < 0f) { sitting = false; return; } // no seat found: keep standing
        seatY = best;
        // Hips a little in from the backrest, but never off the front of the seat.
        hipBack = Mathf.Clamp(back - thigh * 0.3f, front + thigh * 0.25f, front + thigh * 0.9f);
        ready = true;
    }

    void LateUpdate()
    {
        if (!ready || !sitting) return;
        if (npc != null && ((npc.State == NPCEvacuate.NPCState.Evacuating && !npc.LeavingSeat) || npc.State == NPCEvacuate.NPCState.Escaped))
        {
            sitting = false; // stand up and go
            return;
        }

        Transform root = transform;
        Vector3 fwd = root.forward, up = Vector3.up;
        // Hips: down onto the seat.
        Vector3 hipPos = root.position - fwd * hipBack;
        hipPos.y = seatY + thigh * 0.2f + hipsAboveJoints;   // on the cushion, not sunk into it
        hips.position = hipPos;

        // Thighs forward along the seat; shins reach down so the feet rest on the floor; feet flat.
        float floorY = root.position.y + ankleH;
        Leg(lUpper, lLower, lFoot, lToes, fwd, up, floorY);
        Leg(rUpper, rLower, rFoot, rToes, fwd, up, floorY);
    }

    void Leg(Transform upper, Transform lower, Transform foot, Transform toes, Vector3 fwd, Vector3 up, float floorY)
    {
        if (upper == null || lower == null || foot == null) return;
        Aim(upper, lower, fwd);
        Vector3 knee = lower.position;
        float dy = knee.y - floorY;
        Vector3 shinDir = dy >= shin * 0.98f ? -up                                  // too high: feet hang
                        : (-up * Mathf.Max(dy, 0f) + fwd * Mathf.Sqrt(Mathf.Max(0f, shin * shin - dy * dy)));
        Aim(lower, foot, shinDir);
        if (toes != null) Aim(foot, toes, fwd - up * 0.45f);   // ankle -> toes slopes down like this when the sole is flat
    }

    static void Aim(Transform bone, Transform child, Vector3 dir)
    {
        if (bone == null || child == null) return;
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-6f) return;
        bone.rotation = Quaternion.FromToRotation(cur, dir.normalized) * bone.rotation;
    }
}
