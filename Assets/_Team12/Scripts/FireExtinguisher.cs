using UnityEngine;

/// <summary>
/// E to pick up, Q to drop, hold LEFT click to spray at the fire in front of you.
/// Finds the nearest burning FireNode inside a cone in front of the camera, so
/// fire nodes don't need colliders.
/// </summary>
public class FireExtinguisher : HoldableItem
{
    public float range = 4f;
    public float coneAngle = 30f;
    public float extinguishPerSecond = 0.35f;
    public ParticleSystem spray;

    public override void OnUseHold(InteractionController user)
    {
        if (spray != null && !spray.isPlaying) spray.Play();
        if (user.eye == null) return;

        var eye = user.eye.transform;
        FireNode best = null;
        float bestDist = range;
        foreach (var node in FindObjectsByType<FireNode>(FindObjectsSortMode.None))
        {
            if (node.CurrentState != FireNode.State.Burning) continue;
            Vector3 to = node.transform.position - eye.position;
            float d = to.magnitude;
            if (d > bestDist) continue;
            if (Vector3.Angle(eye.forward, to) > coneAngle) continue;
            best = node;
            bestDist = d;
        }
        if (best != null) best.Extinguish(extinguishPerSecond * Time.deltaTime);
    }

    public override void OnUseUp(InteractionController user)
    {
        if (spray != null) spray.Stop();
    }
}
