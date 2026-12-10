using System.Collections;
using UnityEngine;

/// <summary>
/// The two display cats in the briefing room: they sit on their cushions.
/// The sitting pose is lower than the standing pose the room tool measured, so once the
/// animation has settled the cat is moved down until its lowest bone rests on seatY.
/// Decoration only; the cats you rescue are the ones in the restaurant.
/// </summary>
public class BriefingCat : MonoBehaviour
{
    static readonly int SitHash = Animator.StringToHash("Sitting_Idle");

    [Tooltip("World height of the cushion surface (set by the briefing-room tool).")]
    public float seatY = float.NaN;
    [Tooltip("Extra height above the seat, as a fraction of the cat's height (paws/fur below the bones).")]
    public float padding = 0.03f;

    IEnumerator Start()
    {
        var anim = GetComponentInChildren<Animator>();
        if (anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, SitHash))
            anim.Play(SitHash, 0, Random.value); // random start so the two cats aren't in sync

        if (float.IsNaN(seatY)) yield break;
        for (int i = 0; i < 6; i++) yield return null; // let the sitting pose take effect

        float min = float.MaxValue, max = float.MinValue;
        foreach (var t in GetComponentsInChildren<Transform>())
        {
            if (t == transform || t.GetComponent<Renderer>() != null) continue; // bones only
            min = Mathf.Min(min, t.position.y);
            max = Mathf.Max(max, t.position.y);
        }
        if (min == float.MaxValue) yield break;
        transform.position += Vector3.up * (seatY + (max - min) * padding - min);
    }
}
