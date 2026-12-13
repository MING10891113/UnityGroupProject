using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Orchestrates the fire for the whole scene: starts it at the origin node(s) and
/// tracks how many nodes are burning.
///
/// Performance fallback: untick "Allow Spread" and the fire stays on the start
/// nodes only (fixed fire points, no spreading). "Max Burning" caps how many nodes
/// can burn at the same time.
/// </summary>
public class FireManager : MonoBehaviour
{
    public static FireManager Instance { get; private set; }

    public List<FireNode> allNodes = new List<FireNode>();
    public FireNode originNode;

    [Tooltip("Extra nodes that ignite together with the origin (useful when spreading is off).")]
    public List<FireNode> extraStartNodes = new List<FireNode>();

    [Header("Start")]
    [Tooltip("Off when GameManager's shift phase decides when the fire starts.")]
    public bool autoStart = true;
    public float startDelay = 10f;

    [Header("Spread / performance")]
    public bool allowSpread = true;
    [Min(1)] public int maxBurning = 4;

    public System.Action OnFireStarted;
    public System.Action<int, int> OnFireProgress; // burning count, total count

    public bool Started { get; private set; }
    public int BurningCount { get; private set; }

    void Awake() => Instance = this;

    void Start()
    {
        if (allNodes.Count == 0)
            allNodes.AddRange(FindObjectsByType<FireNode>(FindObjectsSortMode.None));

        foreach (var node in allNodes)
        {
            if (node == null) continue;
            node.OnIgnited += HandleIgnited;
            node.OnExtinguished += HandleExtinguished;
        }

        if (autoStart) StartCoroutine(StartFireAfterDelay());
    }

    IEnumerator StartFireAfterDelay()
    {
        yield return new WaitForSeconds(startDelay);
        StartFire();
    }

    /// <summary>Ignites the origin (and extra start nodes). Safe to call more than once.</summary>
    public void StartFire()
    {
        if (Started) return;
        Started = true;
        if (originNode != null) originNode.Ignite();
        foreach (var n in extraStartNodes)
            if (n != null) n.Ignite();
        OnFireStarted?.Invoke();
    }

    /// <summary>FireNode asks this before igniting its neighbours.</summary>
    public bool CanSpread() => allowSpread && BurningCount < maxBurning + (GasBoost ? gasExtraBurning : 0);

    [Header("Difficulty (set by GameManager)")]
    [Tooltip("Multiplies every node's spreadDelay (difficulty: >1 slower, <1 faster).")]
    public float spreadDelayScale = 1f;
    [Tooltip("While the gas is left open (hard mode): spread delay multiplier, flame size / danger radius multiplier, extra burning points.")]
    public float gasSpreadScale = 0.5f;
    public float gasFlameScale = 1.4f;
    public int gasExtraBurning = 2;

    /// <summary>Hard mode with the gas still open: the fire grows.</summary>
    public bool GasBoost { get; private set; }
    public float SpreadDelayScale => spreadDelayScale * (GasBoost ? gasSpreadScale : 1f);
    public float DangerScale => GasBoost ? gasFlameScale : 1f;

    /// <summary>Turn the "gas is feeding the fire" boost on or off (bigger flames, faster spread).</summary>
    public void SetGasBoost(bool on)
    {
        if (GasBoost == on) return;
        GasBoost = on;
        foreach (var n in allNodes) if (n != null) n.SetFlameScale(DangerScale);
    }

    void HandleIgnited(FireNode node)
    {
        BurningCount++;
        OnFireProgress?.Invoke(BurningCount, allNodes.Count);
    }

    void HandleExtinguished(FireNode node)
    {
        BurningCount = Mathf.Max(0, BurningCount - 1);
        OnFireProgress?.Invoke(BurningCount, allNodes.Count);
    }

    /// <summary>True once a node flagged blocksPath = true is on fire (e.g. blocks the kitchen exit).</summary>
    public bool AnyBlockingNodeBurning()
    {
        foreach (var n in allNodes)
            if (n != null && n.blocksPath && n.CurrentState == FireNode.State.Burning) return true;
        return false;
    }
}
