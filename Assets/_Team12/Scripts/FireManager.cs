using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Orchestrates the fire timeline for the whole scene: starts the fire at the
/// origin node after a delay, and reports progress for UI / difficulty.
/// </summary>
public class FireManager : MonoBehaviour
{
    public List<FireNode> allNodes = new List<FireNode>();
    public FireNode originNode;
    public float startDelay = 10f;

    public System.Action OnFireStarted;
    public System.Action<int, int> OnFireProgress; // burning count, total count

    int burningCount;

    void Start()
    {
        if (allNodes.Count == 0)
            allNodes.AddRange(FindObjectsByType<FireNode>(FindObjectsSortMode.None));

        foreach (var node in allNodes)
            node.OnIgnited += HandleIgnited;

        StartCoroutine(StartFireAfterDelay());
    }

    IEnumerator StartFireAfterDelay()
    {
        yield return new WaitForSeconds(startDelay);
        if (originNode != null)
        {
            originNode.Ignite();
            OnFireStarted?.Invoke();
        }
    }

    void HandleIgnited(FireNode node)
    {
        burningCount++;
        OnFireProgress?.Invoke(burningCount, allNodes.Count);
    }

    /// <summary>True once a node flagged blocksPath = true is on fire (e.g. blocks the kitchen exit).</summary>
    public bool AnyBlockingNodeBurning()
    {
        foreach (var n in allNodes)
            if (n.blocksPath && n.CurrentState == FireNode.State.Burning) return true;
        return false;
    }
}
