using UnityEngine;

/// <summary>
/// The two display cats in the briefing room: they sit on their cushions.
/// Decoration only; the cats you rescue are the ones in the restaurant.
/// </summary>
public class BriefingCat : MonoBehaviour
{
    static readonly int SitHash = Animator.StringToHash("Sitting_Idle");

    Animator anim;

    void Start()
    {
        anim = GetComponentInChildren<Animator>();
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (anim.HasState(0, SitHash)) anim.Play(SitHash, 0, Random.value); // start at a random point so the two cats aren't in sync
    }
}
