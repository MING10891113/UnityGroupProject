using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One fire "epicenter" in the restaurant (stove, a counter, a doorway...).
/// Fire doesn't need to be simulated continuously across every surface —
/// a small, pre-placed graph of nodes that ignite their neighbours after a
/// delay reads as believable fire spread while staying O(number of nodes),
/// which is what keeps this cheap.
/// </summary>
public class FireNode : MonoBehaviour
{
    public enum State { Unlit, Burning, Extinguished }

    [Header("Spread")]
    public List<FireNode> connectedNodes = new List<FireNode>();
    public float spreadDelay = 15f;
    [Range(0f, 1f)] public float spreadChance = 1f;

    [Header("Health")]
    public float maxHeat = 1f;
    float heat;

    [Header("Visual")]
    public FireVisualEffect visualEffect;

    [Header("Danger")]
    public float dangerRadius = 1.5f;
    public bool blocksPath = false; // true for nodes sitting on the route to an exit

    public State CurrentState { get; private set; } = State.Unlit;

    /// <summary>Danger radius right now (bigger while the gas feeds the fire in hard mode).</summary>
    public float DangerRadius => dangerRadius * (FireManager.Instance != null ? FireManager.Instance.DangerScale : 1f);

    ParticleSystem[] particles;
    float[] baseSizes;

    /// <summary>Make the flames bigger / back to normal (particle start size).</summary>
    public void SetFlameScale(float scale)
    {
        if (visualEffect == null) return;
        if (particles == null)
        {
            particles = visualEffect.GetComponentsInChildren<ParticleSystem>(true);
            baseSizes = new float[particles.Length];
            for (int i = 0; i < particles.Length; i++) baseSizes[i] = particles[i].main.startSizeMultiplier;
        }
        for (int i = 0; i < particles.Length; i++)
        {
            var m = particles[i].main;
            m.startSizeMultiplier = baseSizes[i] * scale;
        }
    }

    public System.Action<FireNode> OnIgnited;
    public System.Action<FireNode> OnExtinguished;

    void Awake()
    {
        if (visualEffect == null) visualEffect = GetComponentInChildren<FireVisualEffect>(true);
        if (visualEffect != null) visualEffect.SetActive(false);
    }

    public void Ignite()
    {
        if (CurrentState != State.Unlit) return;

        CurrentState = State.Burning;
        heat = maxHeat;
        if (visualEffect != null) visualEffect.SetActive(true);
        OnIgnited?.Invoke(this);
        StartCoroutine(SpreadRoutine());
    }

    IEnumerator SpreadRoutine()
    {
        float waited = 0f;
        while (waited < spreadDelay)   // the delay can change while waiting (gas closed / left open)
        {
            var m = FireManager.Instance;
            waited += Time.deltaTime / Mathf.Max(0.05f, m != null ? m.SpreadDelayScale : 1f);
            yield return null;
        }

        // Keep trying while burning: FireManager may hold spreading back
        // (spreading turned off, or too many nodes burning at once).
        while (CurrentState == State.Burning)
        {
            var fm = FireManager.Instance;
            if (fm == null || fm.CanSpread())
            {
                foreach (var neighbour in connectedNodes)
                {
                    if (fm != null && !fm.CanSpread()) break;
                    if (neighbour != null && neighbour.CurrentState == State.Unlit && Random.value <= spreadChance)
                        neighbour.Ignite();
                }
                yield break;
            }
            yield return new WaitForSeconds(2f);
        }
    }

    /// <summary>Called repeatedly (e.g. from a fire extinguisher) to put this node out.</summary>
    public void Extinguish(float amount)
    {
        if (CurrentState != State.Burning) return;
        heat -= amount;
        if (heat <= 0f)
        {
            CurrentState = State.Extinguished;
            if (visualEffect != null) visualEffect.SetActive(false);
            StopAllCoroutines();
            OnExtinguished?.Invoke(this);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dangerRadius);
        Gizmos.color = Color.yellow;
        foreach (var n in connectedNodes)
            if (n != null) Gizmos.DrawLine(transform.position, n.transform.position);
    }
}
