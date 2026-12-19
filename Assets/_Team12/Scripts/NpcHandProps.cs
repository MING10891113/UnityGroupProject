using UnityEngine;

/// <summary>
/// What a customer holds while eating / drinking (cup, bowl, spoon - children of the hand bones, so they
/// move with the animation). Tools > Team12 > Apply NPC Skins fills the list.
/// When the customer gets up to run out, they put the things down (hidden), so nobody flees holding a bowl.
/// </summary>
public class NpcHandProps : MonoBehaviour
{
    public GameObject[] held = new GameObject[0];

    NPCEvacuate npc;

    void Start() => npc = GetComponent<NPCEvacuate>();

    void Update()
    {
        if (npc == null) return;
        if (npc.State != NPCEvacuate.NPCState.Evacuating && npc.State != NPCEvacuate.NPCState.Escaped) return;
        foreach (var g in held) if (g != null) g.SetActive(false);
        enabled = false;
    }
}
