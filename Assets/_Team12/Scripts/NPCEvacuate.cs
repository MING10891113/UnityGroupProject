using UnityEngine;

/// <summary>
/// Ambient customer / coworker. Plays whatever Animator it has (eating, cooking...)
/// and simply evacuates (disappears) a moment after the fire starts.
/// Swap for NavMesh-based fleeing later if you bake a NavMesh.
/// </summary>
public class NPCEvacuate : MonoBehaviour
{
    public float evacuateDelay = 2f;

    public void OnFireStarted()
    {
        Invoke(nameof(Leave), evacuateDelay);
    }

    void Leave() => gameObject.SetActive(false);
}
