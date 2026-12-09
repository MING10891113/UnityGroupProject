using UnityEngine;

/// <summary>
/// Procedural "panic" body language for humanoid NPCs, made in code (no animation clips needed).
///   Panicking (fire started, waiting for the alarm): head darts left and right, the body
///     trembles and leans back, both hands come up towards the face.
///   Evacuating (walking to the exit): legs step, arms swing, body leans forward,
///     still glancing around.
/// Runs in LateUpdate on top of the (frozen) Animator pose, and only moves bones, so it
/// works with any humanoid rig. If proper clips (e.g. from Mixamo) are added later,
/// lower `weightScale` or switch this component off.
/// </summary>
[RequireComponent(typeof(NPCEvacuate))]
public class PanicMotion : MonoBehaviour
{
    [Range(0f, 1f)] public float weightScale = 1f;

    [Header("Look around")]
    public float lookSpeed = 2.4f;
    public float lookAngle = 45f;

    [Header("Tremble")]
    public float trembleAngle = 2.5f;
    public float trembleSpeed = 14f;

    [Header("Walking")]
    public float stepsPerSecond = 1.8f;  // full stride cycles per second
    public float legSwing = 0.5f;
    public float armSwing = 0.55f;

    NPCEvacuate npc;
    Animator anim;
    bool hasRig;
    bool captured;

    Transform spine, chest, neck, head;
    Transform lUpperArm, lLowerArm, lHand, rUpperArm, rLowerArm, rHand;
    Transform lUpperLeg, lLowerLeg, lFoot, rUpperLeg, rLowerLeg, rFoot;
    Transform[] bones;        // every bone this script moves
    Quaternion[] basePose;    // their local rotations in the frozen Animator pose

    float weight; // 0 calm .. 1 full panic
    float move;   // 0 standing .. 1 walking
    float phase;
    float seed;

    void Awake()
    {
        npc = GetComponent<NPCEvacuate>();
        anim = GetComponentInChildren<Animator>();
        seed = Random.value * 100f;

        if (anim == null || !anim.isHuman) return;
        spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        chest = anim.GetBoneTransform(HumanBodyBones.Chest);
        neck = anim.GetBoneTransform(HumanBodyBones.Neck);
        head = anim.GetBoneTransform(HumanBodyBones.Head);
        lUpperArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        lLowerArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
        rUpperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        rLowerArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
        rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        lUpperLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        lLowerLeg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        rUpperLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        rLowerLeg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        hasRig = head != null || lUpperArm != null;
        bones = new[] { spine, chest, neck, head, lUpperArm, lLowerArm, rUpperArm, rLowerArm,
                        lUpperLeg, lLowerLeg, rUpperLeg, rLowerLeg };
    }

    void LateUpdate()
    {
        bool active = npc.State == NPCEvacuate.NPCState.Panicking || npc.State == NPCEvacuate.NPCState.Evacuating;
        weight = Mathf.MoveTowards(weight, active ? 1f : 0f, Time.deltaTime * 2.5f);
        if (!hasRig || weight <= 0f) return;

        // The Animator is frozen once the fire starts; remember that pose once and rebuild
        // from it every frame so nothing accumulates even if the Animator stops writing.
        if (!captured)
        {
            basePose = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) basePose[i] = Local(bones[i]);
            captured = true;
        }
        for (int i = 0; i < bones.Length; i++) SetLocal(bones[i], basePose[i]);

        float w = weight * weightScale;
        move = Mathf.MoveTowards(move, npc.MoveAmount, Time.deltaTime * 4f);
        phase += Time.deltaTime * stepsPerSecond * Mathf.PI * 2f * move;
        float t = Time.time + seed;
        Transform root = transform;

        // ---- torso: lean (back when frozen in shock, forward when hurrying) + tremble ----
        float lean = Mathf.Lerp(-6f, 10f, move);
        float trembleX = (Mathf.PerlinNoise(t * trembleSpeed, seed) - 0.5f) * 2f * trembleAngle;
        float trembleZ = (Mathf.PerlinNoise(seed, t * trembleSpeed) - 0.5f) * 2f * trembleAngle;
        Rotate(spine ? spine : chest, root.right, (lean + trembleX) * w);
        Rotate(chest, root.forward, trembleZ * w);

        // ---- head: darting glances, smaller while walking ----
        float look = Mathf.Sin(t * lookSpeed) * lookAngle + Mathf.Sin(t * lookSpeed * 2.7f) * 10f;
        look *= Mathf.Lerp(1f, 0.35f, move);
        Rotate(head ? head : neck, root.up, look * w);
        Rotate(head ? head : neck, root.right, Mathf.Sin(t * lookSpeed * 1.7f) * 6f * w);

        // ---- arms: hands up near the face when standing, swinging when walking ----
        float s = Mathf.Sin(phase);
        for (int side = -1; side <= 1; side += 2)
        {
            bool left = side < 0;
            Vector3 upperPanic = new Vector3(0.35f * side, -0.3f, 0.9f);
            Vector3 lowerPanic = new Vector3(-0.35f * side, 0.9f, 0.35f);
            float swing = (left ? -s : s) * armSwing; // arms opposite to the legs
            Vector3 upperWalk = new Vector3(0.15f * side, -0.95f, swing);
            Vector3 lowerWalk = new Vector3(-0.05f * side, 0.15f, 1f);

            Vector3 upperDir = root.TransformDirection(Vector3.Lerp(upperPanic, upperWalk, move).normalized);
            Vector3 lowerDir = root.TransformDirection(Vector3.Lerp(lowerPanic, lowerWalk, move).normalized);
            Aim(left ? lUpperArm : rUpperArm, left ? lLowerArm : rLowerArm, upperDir, w);
            Aim(left ? lLowerArm : rLowerArm, left ? lHand : rHand, lowerDir, w);
        }

        // ---- legs: only while moving ----
        float lw = w * move;
        if (lw > 0.001f)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                bool left = side < 0;
                float ls = left ? s : -s;
                float knee = Mathf.Max(0f, -Mathf.Cos(phase + (left ? 0f : Mathf.PI))) * 0.7f;
                Vector3 upperDir = root.TransformDirection(new Vector3(0f, -1f, ls * legSwing).normalized);
                Vector3 lowerDir = root.TransformDirection(new Vector3(0f, -1f, ls * legSwing * 0.4f - knee).normalized);
                Aim(left ? lUpperLeg : rUpperLeg, left ? lLowerLeg : rLowerLeg, upperDir, lw);
                Aim(left ? lLowerLeg : rLowerLeg, left ? lFoot : rFoot, lowerDir, lw);
            }
        }
    }

    /// <summary>Turns `bone` so the segment bone -> child points (partly, by w) along `worldDir`.</summary>
    static void Aim(Transform bone, Transform child, Vector3 worldDir, float w)
    {
        if (bone == null || child == null) return;
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-6f) return;
        Vector3 target = Vector3.Slerp(cur.normalized, worldDir, w);
        bone.rotation = Quaternion.FromToRotation(cur, target) * bone.rotation;
    }

    static void Rotate(Transform bone, Vector3 worldAxis, float degrees)
    {
        if (bone == null || Mathf.Abs(degrees) < 0.001f) return;
        bone.rotation = Quaternion.AngleAxis(degrees, worldAxis) * bone.rotation;
    }

    static Quaternion Local(Transform t) => t != null ? t.localRotation : Quaternion.identity;
    static void SetLocal(Transform t, Quaternion q) { if (t != null) t.localRotation = q; }
}
