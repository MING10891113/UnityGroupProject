using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kept on Team12_Decor: the original materials of the walls and floors the decoration tool
/// re-skinned (plus the camera rendering path and ambient light it changed), so "Remove Restaurant Decoration" (or a rebuild) can put them back exactly.
/// </summary>
public class DecorBackup : MonoBehaviour
{
    public List<Renderer> renderers = new List<Renderer>();
    public List<int> counts = new List<int>();          // materials per renderer
    public List<Material> materials = new List<Material>();
    public Camera playerCamera;           // player camera switched to deferred rendering
    public DeferredFog addedFog;          // fog effect added to that camera
    public int cameraPath = -1;           // its original RenderingPath
    public float ambientIntensity = -1f;  // original RenderSettings.ambientIntensity
    public List<Renderer> hidden = new List<Renderer>();   // renderers the tool switched off (old entrance)
    public Transform spawn;                  // RestaurantSpawn, turned to face the bar
    public Quaternion spawnRotation = Quaternion.identity;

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
        foreach (var r in hidden) if (r != null) r.enabled = true;
        if (spawn != null) spawn.rotation = spawnRotation;
    }
}
