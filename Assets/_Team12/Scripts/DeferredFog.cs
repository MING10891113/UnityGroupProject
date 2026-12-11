using UnityEngine;

/// <summary>
/// Draws the scene fog on a camera that uses deferred rendering (where Unity skips its built-in
/// fog). The smoke layer drives RenderSettings.fog / fogDensity / fogColor as before; this just
/// makes that fog visible. Added to the player camera by the decoration tool.
/// </summary>
[RequireComponent(typeof(Camera))]
public class DeferredFog : MonoBehaviour
{
    public Shader fogShader;
    Material mat;
    Camera cam;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        if (fogShader == null) fogShader = Shader.Find("Hidden/Team12/DeferredFog");
        if (fogShader != null && fogShader.isSupported) mat = new Material(fogShader) { hideFlags = HideFlags.HideAndDontSave };
    }

    void OnDisable()
    {
        if (mat != null) DestroyImmediate(mat);
    }

    [ImageEffectOpaque]
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat == null || !RenderSettings.fog || RenderSettings.fogDensity <= 0f ||
            cam.actualRenderingPath != RenderingPath.DeferredShading)
        {
            Graphics.Blit(src, dst);
            return;
        }
        mat.SetFloat("_FogDensity", RenderSettings.fogDensity);
        Graphics.Blit(src, dst, mat);
    }
}
