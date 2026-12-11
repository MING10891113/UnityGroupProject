using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kept on Team12_Decor: the original materials of the walls and floors the decoration tool
/// re-skinned, so "Remove Restaurant Decoration" (or a rebuild) can put them back exactly.
/// </summary>
public class DecorBackup : MonoBehaviour
{
    public List<Renderer> renderers = new List<Renderer>();
    public List<int> counts = new List<int>();          // materials per renderer
    public List<Material> materials = new List<Material>();

    public void Record(Renderer r)
    {
        if (r == null || renderers.Contains(r)) return;
        renderers.Add(r);
        var m = r.sharedMaterials;
        counts.Add(m.Length);
        materials.AddRange(m);
    }

    public void RestoreAll()
    {
        int at = 0;
        for (int i = 0; i < renderers.Count; i++)
        {
            int n = counts[i];
            if (renderers[i] != null) renderers[i].sharedMaterials = materials.GetRange(at, n).ToArray();
            at += n;
        }
    }
}
